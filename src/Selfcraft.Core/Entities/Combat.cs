using Selfcraft.Core.Items;

namespace Selfcraft.Core.Entities;

/// <summary>
/// Was einen Treffer aufhält: Fell, Haut und Panzer eines Wesens, beim Spieler die Rüstung an der getroffenen Stelle
/// (<see cref="ArmorParts.GuardAt"/>).
/// </summary>
/// <param name="Share">Dieser Anteil des Schadens wird abgehalten (0 bis 1), nachdem <paramref name="Flat"/> abgezogen ist.</param>
/// <param name="Flat">So viele Lebenspunkte gehen vorher ganz ab. Tiere und Monster haben keinen Abzug.</param>
/// <param name="Level">Schutzstufe: Bis zu ihr verliert die Rüstung je Schadensstufe des Angreifers nur wenig, darüber viel.</param>
/// <param name="Within">Faktor auf diesen kleinen Verlust, <paramref name="Beyond"/> auf den großen darüber (Leder und Platte geben langsamer nach).</param>
/// <param name="Rest">Faktor auf das, was am Ende durchkommt: Eine Bauart hält Hieb, Stich und Wucht verschieden gut aus.</param>
public readonly record struct Guard(double Share, double Flat = 0, int Level = 0, double Within = 1, double Beyond = 1, double Rest = 1)
{
    /// <summary>So viel hält sie ohne Abzug von einem Schlag ab, der an ihr nichts verliert (Schadensstufe 0): die Zahl für die Anzeige.</summary>
    public double Holds => System.Math.Clamp(1 - (1 - Share) * Rest, 0, 1);
}

/// <summary>Womit ein Spieler gerade zuschlägt (<see cref="Combat.StrikeOf"/>).</summary>
public readonly record struct Strike(float Damage, Blow Blow, DamageType Type);

/// <summary>
/// Der Schaden, der durch eine Rüstung kommt. Eine Rechnung für alle, Spieler, Tiere und Monster, und dieselbe wie in Vintage Story
/// (ModSystemWearableStats): Jede Waffe hat eine Schadensstufe, jede Rüstung eine Schutzstufe.
/// </summary>
public static class Combat
{
    /// <summary>So viel Abzug und Anteil verliert die Rüstung je Schadensstufe bis zu ihrer Schutzstufe und je Stufe darüber.</summary>
    public const double FlatWithin = 0.1, FlatBeyond = 0.2, ShareWithin = 0.03, ShareBeyond = 0.15;

    /// <summary>
    /// Der Schaden, der durchkommt. Für jede Stufe von 1 bis <paramref name="level"/> wird die Rüstung schwächer, dann gilt: Schaden minus
    /// Abzug, und vom Rest hält sie ihren Anteil ab.
    /// </summary>
    public static float Through(double damage, int level, Guard guard)
    {
        double flat = guard.Flat, share = guard.Share;
        for (int i = 1; i <= level; i++)
        {
            bool held = i <= guard.Level;
            flat -= held ? FlatWithin * guard.Within : FlatBeyond * guard.Beyond;
            share *= 1 - (held ? ShareWithin * guard.Within : ShareBeyond * guard.Beyond);
        }
        return (float)(System.Math.Max(0, damage - System.Math.Max(0, flat)) * System.Math.Min(1, (1 - System.Math.Clamp(share, 0, 1)) * guard.Rest));
    }

    /// <summary>Was von diesem Treffer durch Fell oder Panzer eines Wesens kommt.</summary>
    public static float Through(double damage, int level, CreatureDef creature, DamageType type) => Through(damage, level, creature.GuardAgainst(type));

    /// <summary>
    /// Rückstoß (Blöcke je Sekunde) auf einen Spieler: Er wächst mit der Wurzel des Schadens. Ein Schlickgänger (4) stößt mit 6, ein Bär mit dem Höchsten.
    /// </summary>
    public static double Shove(double damage) => System.Math.Min(10, 6 * System.Math.Sqrt(damage / 4));

    /// <summary>
    /// Wer schwimmt, schlägt schwächer zu, ohne Grund unter den Füßen noch etwas mehr, und nur mit einem Stich kommt man durchs Wasser: Anteil des
    /// Schadens, der bleibt.
    /// </summary>
    public static double Afloat(DamageType type, bool grounded) => 0.7 * (grounded ? 1 : 0.8) * (type == DamageType.Pierce ? 1 : 0.2);

    /// <summary>
    /// Nach einem Treffer ist man so lange (Sekunden) unverwundbar, wenn er mehr als <see cref="GraceFrom"/> Leben gekostet hat, Spieler wie Tier:
    /// Ein Rudel trifft höchstens zweimal je Sekunde. So in Vintage Story (EntityBehaviorHealth). Kugeln und Schrot gehen trotzdem hindurch, sonst
    /// zählte von zehn Körnern nur eines.
    /// </summary>
    public const double GraceSeconds = 0.5;
    public const float GraceFrom = 0.05f;

    /// <summary>
    /// Der Schlag mit dem, was man in der Hand hat: Waffe, Werkzeug oder die leere Hand; mit einem Bajonett sticht man zu. Server und Spiel
    /// fragen beide hier.
    /// </summary>
    public static Strike StrikeOf(ItemStack held, GunStats? gun = null)
    {
        var tool = ItemRegistry.Tool(held);
        return gun is { Stab: > 0 }
            ? new(ItemRegistry.FistDamage + gun.Stab, gun.Blow, DamageType.Pierce)
            : new(tool?.Damage ?? ItemRegistry.FistDamage, tool?.Blow ?? Blow.Fist, DamageTypes.Of(tool));
    }

    // ---------------- Anzeige ----------------

    /// <summary>„Schaden 3,75, Schadensstufe 2, Hieb“.</summary>
    public static string Text(float damage, int level, DamageType type) => $"Schaden {damage:0.##}, Schadensstufe {level}, {DamageTypes.Name(type)}";

    /// <summary>
    /// Die Werte eines Geschosses mit seiner Schadensart (Breitspitzen hauen, alles andere sticht). Pfeile und Bolzen geben zum Schaden von
    /// Bogen und Armbrust nur einen Zuschlag: „Schaden +1,25, Schadensstufe 3, Stich“.
    /// </summary>
    private static string Text(Hunting.Projectile p) => Hunting.AddsToBow(p.Kind)
        ? $"Schaden {Hunting.Signed(p.Shot.Damage)}, Schadensstufe {p.Shot.Level}, {DamageTypes.Name(DamageTypes.Of(p.Kind))}"
        : Text(p.Shot.Damage, p.Shot.Level, DamageTypes.Of(p.Kind));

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
    /// Beschreibung im Inventar für Waffen und Geschosse (Speere stößt und wirft man), sonst null. Bei Pfeilen und Bolzen steht nur ihr
    /// Zuschlag, ohne den Schaden des Bogens.
    /// </summary>
    public static string? Describe(ItemDef def, ItemStack s)
    {
        var projectile = Hunting.ProjectileOf(def.Id);
        if (def.Tool is { Kind: ToolKind.Sword or ToolKind.Spear or ToolKind.Hammer } plain)
        {
            var t = Sharpening.Adjust(Hardening.Adjust(plain, s), s);
            string thrown = projectile is null ? "" : $"; geworfen: {Text(projectile.Shot.Damage * Hardening.Sharpness(s), projectile.Shot.Level, DamageTypes.Of(projectile.Kind))}";
            return $"{Hardening.Named(def.Name, s)} ({WearRules.Text(t.Durability, s.Data)}, {Text(t.Damage, t.Blow.Level, DamageTypes.Of(t))}{thrown}{Hardening.HeatNote(s)})";
        }
        return def.Tool is null && projectile is not null ? $"{def.Name} ({Text(projectile)})" : null;
    }

    /// <summary>Kampfwerte fürs Nachschlagewerk: im Nahkampf (alles, was härter trifft als die Faust) und als Geschoss.</summary>
    public static IEnumerable<string> Uses(ushort id)
    {
        if (ItemRegistry.Tool(id) is { } t && (t.Damage > ItemRegistry.FistDamage || t.Kind is ToolKind.Sword or ToolKind.Spear))
            yield return "Im Nahkampf: " + Text(t.Damage, t.Blow.Level, DamageTypes.Of(t));
        if (Hunting.ProjectileOf(id) is { } p)
        {
            string how = p.Kind is Hunting.AmmoKind.Spear or Hunting.AmmoKind.Javelin
                ? "Geworfen"
                : Hunting.AddsToBow(p.Kind) ? "Verschossen (zum Schaden von Bogen oder Armbrust)"
                : "Verschossen";
            yield return $"{how}: {Text(p)}";
        }
    }
}
