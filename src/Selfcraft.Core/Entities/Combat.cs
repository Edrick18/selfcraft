using Selfcraft.Core.Items;

namespace Selfcraft.Core.Entities;

/// <summary>
/// Rüstung der Tiere und Monster: sie hält einen Anteil des Schadens ab, und die Durchdringung der Waffe oder des Geschosses übergeht
/// davon ihren Anteil. Die Rüstung der Spieler ist etwas anderes (<see cref="ArmorRules"/>). Alle Zahlen sind vorläufig (Entwurf von Claude).
/// </summary>
public static class Combat
{
    /// <summary>Der Schaden, der durch die Rüstung kommt: Schaden × (1 − Rüstung × (1 − Durchdringung)).</summary>
    public static float ThroughArmor(float damage, float armor, float penetration) => damage * (1 - armor * (1 - penetration));

    // ---------------- Anzeige ----------------

    /// <summary>„Schaden 6, Durchdringung 18 %, Hieb“.</summary>
    public static string Text(float damage, float penetration, DamageType type) =>
        $"Schaden {damage:0.#}, Durchdringung {penetration * 100:0} %, {DamageTypes.Name(type)}";

    /// <summary>Die Werte eines Geschosses mit seiner Schadensart (Breitspitzen hauen, alles andere sticht).</summary>
    private static string Text(Hunting.Projectile p) => Text(p.Shot.Damage, p.Shot.Penetration, DamageTypes.Of(p.Kind));

    /// <summary>„Rüstung 40 %“, oder leer ohne Rüstung.</summary>
    public static string ArmorText(float armor) => armor > 0 ? $"Rüstung {armor * 100:0} %" : "";

    /// <summary>
    /// Die Rüstung eines Tiers im Mittel und je Schadensart, etwa „Rüstung 30 % (Hieb 42 %, Stich 18 %, Wucht 30 %)“. Ohne Rüstung leer;
    /// gleich gute Rüstung gegen alle drei Arten ohne die Klammer.
    /// </summary>
    public static string ArmorTextByType(CreatureDef creature)
    {
        if (creature.Armor <= 0) return "";
        bool even = DamageTypes.All.All(t => System.Math.Abs(creature.Resist(t) - 1) < 0.001f);
        return even
            ? ArmorText(creature.Armor)
            : $"{ArmorText(creature.Armor)} ({string.Join(", ", DamageTypes.All.Select(t => $"{DamageTypes.Name(t)} {creature.ArmorAgainst(t) * 100:0} %"))})";
    }

    /// <summary>
    /// Kampfzeile eines Tiers fürs Nachschlagewerk: wie es angreift und was seine Rüstung abhält, etwa „Greift an mit: Stich. Rüstung 30 %
    /// (Hieb 42 %, Stich 18 %, Wucht 30 %)“ oder „Greift nicht an.“ bei Hase und Huhn.
    /// </summary>
    public static string CreatureLine(CreatureDef creature)
    {
        string attack = creature.Damage > 0 ? $"Greift an mit: {DamageTypes.Name(creature.Attack)}." : "Greift nicht an.";
        return ArmorTextByType(creature) is { Length: > 0 } armor ? $"{attack} {armor}" : attack;
    }

    /// <summary>
    /// Beschreibung im Inventar für Waffen und Geschosse (Speere stößt und wirft man), sonst null. Geschosse zählen voll gespannt
    /// und ohne den Zuschlag des Bogens.
    /// </summary>
    public static string? Describe(ItemDef def, ItemStack s)
    {
        var projectile = Hunting.ProjectileOf(def.Id);
        if (def.Tool is { Kind: ToolKind.Sword or ToolKind.Spear or ToolKind.Hammer } plain)
        {
            var t = Hardening.Adjust(plain, s);
            string thrown = projectile is null ? "" : $"; geworfen: {Text(projectile.Shot.Damage * Hardening.Sharpness(s), projectile.Shot.Penetration, DamageTypes.Of(projectile.Kind))}";
            return $"{Hardening.Named(def.Name, s)} ({WearRules.Text(t.Durability, s.Data)}, {Text(t.Damage, t.Penetration, DamageTypes.Of(t))}{thrown}{Hardening.HeatNote(s)})";
        }
        return def.Tool is null && projectile is not null ? $"{def.Name} ({Text(projectile)})" : null;
    }

    /// <summary>Kampfwerte fürs Nachschlagewerk: im Nahkampf (alles, was durchdringt) und als Geschoss.</summary>
    public static IEnumerable<string> Uses(ushort id)
    {
        if (ItemRegistry.Tool(id) is { } t && (t.Penetration > 0 || t.Kind is ToolKind.Sword or ToolKind.Spear))
            yield return "Im Nahkampf: " + Text(t.Damage, t.Penetration, DamageTypes.Of(t));
        if (Hunting.ProjectileOf(id) is { } p)
        {
            string how = p.Kind is Hunting.AmmoKind.Spear or Hunting.AmmoKind.Javelin
                ? "Geworfen, voll ausgeholt"
                : p.Kind is Hunting.AmmoKind.Harpoon or Hunting.AmmoKind.Dart ? "Verschossen"
                : "Verschossen (Bogen und Armbrust vervielfachen den Schaden)";
            yield return $"{how}: {Text(p)}";
        }
    }
}
