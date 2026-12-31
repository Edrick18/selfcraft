using Selfcraft.Core.Audio;

namespace Selfcraft.Core.Items;

/// <summary>
/// Wie ein Heilmittel wirkt (am Gegenstand, <see cref="ItemDef.Heal"/>). Man hält die rechte Taste, bis <paramref name="UseSeconds"/> um sind;
/// dann heilt es sofort <paramref name="Instant"/> Lebenspunkte und gibt dazu <paramref name="Over"/> Lebenspunkte verteilt auf
/// <paramref name="Seconds"/> Sekunden (siehe <see cref="Server.Vitals.ApplyHeal"/>). Ohne Verletzung (volles Leben) lässt es sich nicht anwenden.
/// </summary>
/// <param name="Alcohol">Rausch, den es mitbringt (Tinkturen und Tränke auf Branntwein), 0 bis 1.</param>
/// <param name="Warmth">Wärmt die Körpertemperatur um so viele Grad auf, höchstens bis normal (Tee).</param>
/// <param name="Leftover">Gegenstand, der übrig bleibt (Becher, Schüssel, Tiegel), 0 für nichts.</param>
/// <param name="Uses">Wie oft es sich anwenden lässt, ehe es verbraucht ist (Verbandskasten); 1 = ein Stück je Anwendung aus dem Stapel.</param>
/// <param name="Epoch">Aus welcher Zeit es stammt (für das Lexikon und die Beute in alten Truhen).</param>
public sealed record HealInfo(float Instant, float Over, float Seconds, float UseSeconds, float Alcohol = 0, float Warmth = 0, ushort Leftover = 0, int Uses = 1,
    Epoch Epoch = Epoch.Stone)
{
    /// <summary>Geht durch Rüstung hindurch: Sie macht das Anlegen nicht länger (Autoinjektor).</summary>
    public bool ThroughArmor { get; init; }

    /// <summary>Alles, was es an Leben bringt.</summary>
    public float Total => Instant + Over;
}

/// <summary>Heilmittel: Kräuter, Umschläge, Verbände, Salben, Tinkturen und Tränke. Die Gegenstände stehen in den Heil-Dateien, hier nur das Gerüst.</summary>
public static class Healing
{
    /// <summary>
    /// So viel Heilung wartet höchstens im Körper auf ihre Wirkung (mehrere Umschläge hintereinander häufen sich nicht ohne Grenze).
    /// Abgeglichen (docs/Heilmittel-Zahlen.md, vorläufig, von Claude gesetzt): 15 = das Grundleben (<c>WorldSettings.PlayerHealth</c>); mehr im Voraus
    /// anzuhäufen ist sinnlos, und höchstens zwei der stärksten Anwendungen (Überzeit 7,5) passen ganz hinein, die dritte verpufft zum Teil: Wer Verbände
    /// stapelt statt zu warten, verschwendet sie. Vorher 20, das ließ fast drei volle Anwendungen zu.
    /// </summary>
    public const float PoolCap = 15;

    /// <summary>
    /// Sekunden Pause zwischen zwei Anwendungen (auf dem Server). Abgeglichen (vorläufig, von Claude gesetzt): ein Boden gegen Spam, kürzer als jede
    /// Anwendungsdauer (kleinste 1,5 s), damit ehrliches Halten der Taste nie ausgebremst wird; das Tempo bestimmt die Anwendungsdauer.
    /// </summary>
    public const double Pause = 0.8;

    /// <summary>So lange dauert eine Anwendung in voller Plattenrüstung, die am meisten im Weg ist.</summary>
    public const double SlowestUse = 10;

    /// <summary>
    /// So lange hält man die Taste für dieses Heilmittel. Rüstung am Körper dessen, der es anlegt, macht nur das Anlegen länger
    /// (<see cref="Burden.Heal"/>), die Heilung bleibt ganz. So in Vintage Story (CollectibleBehaviorHealingItem).
    /// </summary>
    public static double UseSeconds(HealInfo heal, double burden = 0) =>
        heal.ThroughArmor ? heal.UseSeconds : heal.UseSeconds + System.Math.Max(0, SlowestUse - heal.UseSeconds) * System.Math.Clamp(burden, 0, 1);

    /// <summary>Die Wirkung dieses Gegenstands, oder null, wenn er kein Heilmittel ist.</summary>
    public static HealInfo? Of(ushort id) => ItemRegistry.Exists(id) ? ItemRegistry.Get(id).Heal : null;

    public static bool Is(ushort id) => Of(id) is not null;

    /// <summary>Alle Heilmittel einer Epoche (für das Lexikon und die Beute).</summary>
    public static IEnumerable<ItemDef> OfEpoch(Epoch epoch) => ItemRegistry.All.Where(d => d.Heal is { } h && h.Epoch == epoch);

    /// <summary>
    /// Alle Heilmittel-Gegenstände, aus den Dateien der Teile zusammengesetzt (Kräuter, Verbände, Tinkturen). Die Reihenfolge ist Teil des
    /// Spiels: neue hinten anhängen.
    /// </summary>
    public static IEnumerable<ItemDef> Defs() =>
    [
        .. HealingHerbs.Defs(),
        .. HealingBandages.Defs(),
        .. HealingTinctures.Defs(),
    ];

    /// <summary>
    /// „Wo man es findet“ für Dinge, die man nicht (nur) herstellt, etwa Kräuter in der Wildnis: Fragt der Reihe nach die Teile; leer, wenn niemand
    /// etwas dazu sagt.
    /// </summary>
    public static string? Source(ushort id) => HealingHerbs.Source(id) ?? HealingBandages.Source(id) ?? HealingTinctures.Source(id);

    /// <summary>
    /// Die Wirkung in einem Satz für die Anzeige am Gegenstand: Beispiel „heilt 3 sofort, dazu 2 über 10 s“ (nur Dauerwirkung: „heilt 4 über 10 s“),
    /// mit Rest-Anwendungen beim Verbandskasten.
    /// </summary>
    public static string Describe(HealInfo h, int used = 0)
    {
        var parts = new List<string>();
        if (h.Instant > 0) parts.Add($"heilt {h.Instant:0.#} sofort");
        if (h.Over > 0) parts.Add($"{(h.Instant > 0 ? "dazu " : "heilt ")}{h.Over:0.#} über {h.Seconds:0} s");
        if (h.Warmth > 0) parts.Add($"wärmt um {h.Warmth:0.#} °C");
        if (h.Alcohol > 0) parts.Add("steigt zu Kopf");
        string text = string.Join(", ", parts);
        return h.Uses > 1 ? $"{text}; noch {h.Uses - used} von {h.Uses} Anwendungen" : text;
    }

    /// <summary>
    /// Welcher Klang beim Anwenden: Verbände und der Verbandskasten rascheln (<see cref="Sound.Bandage"/>), Salben und Umschläge schmieren
    /// (<see cref="Sound.Salve"/>), Tee, Tinkturen und Tränke (und alles, was einen Becher hinterlässt) gluckern (<see cref="Sound.Drink"/>), alles andere
    /// wird gekaut (<see cref="Sound.Eat"/>). Entschieden wird am Namen und am Schlüssel, damit neue Heilmittel ohne Zutun den passenden Klang bekommen.
    /// </summary>
    public static Sound SoundOf(ItemDef def)
    {
        if (def.Id is ItemIds.SprayBandage or Content.LateIds.Injector) return Sound.Spray;
        if (def.Id == Content.LateIds.Infusion) return Sound.Drink;
        string name = def.Name.ToLowerInvariant();
        var key = def.Key.ToLowerInvariant().Split('_');
        if (name.Contains("verband") || name.Contains("kasten") || key.Contains("bandage") || key.Contains("kit")) return Sound.Bandage;
        if (name.Contains("salbe") || name.Contains("umschlag") || key.Contains("salve") || key.Contains("poultice")) return Sound.Salve;
        if (name.EndsWith("tee") || name.Contains("tinktur") || name.Contains("trank") || key.Contains("tea") || key.Contains("tincture") || key.Contains("draught")
            || key.Contains("potion") || def.Heal is { Leftover: ItemIds.Cup }) return Sound.Drink;
        return Sound.Eat;
    }

    /// <summary>Alle Rezepte im Raster für Heilmittel (Nummern 1100–1199, siehe Teile).</summary>
    public static IEnumerable<Recipe> Recipes() =>
    [
        .. HealingHerbs.Recipes(),
        .. HealingBandages.Recipes(),
        .. HealingTinctures.Recipes(),
    ];
}
