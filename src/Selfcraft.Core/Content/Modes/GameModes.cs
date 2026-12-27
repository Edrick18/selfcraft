using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content.Modes;

// Spielmodi wie in Vintage Story: Überleben, Kreativ und Zuschauen. Die Zahlen folgen VS (Gast 0, Überleben 1, Kreativ 2, Zuschauen 3)
// und stehen in Nachrichten.

/// <summary>Der Spielmodus eines Spielers.</summary>
public enum GameMode : byte { Survival = 1, Creative = 2, Spectator = 3 }

/// <summary>Flugart im Kreativmodus: aus, Fliegen, Fliegen durch Blöcke.</summary>
public enum FlyMode : byte { Off, Fly, NoClip }

/// <summary>Zahlen und Regeln zum Fliegen (<see cref="Physics.PlayerBody"/>).</summary>
public static class Flying
{
    /// <summary>So schnell fliegt man bei Tempo 1 (Blöcke je Sekunde).</summary>
    public const double BaseSpeed = 10;

    /// <summary>Mit der Renntaste so viel mal so schnell.</summary>
    public const double SprintFactor = 2;

    /// <summary>Schneller geht es nie, sonst hielte der Server die Schritte nach einem Ruckler für Sprünge.</summary>
    public const double Fastest = 80;

    /// <summary>Grenzen für das Tempo (F1 und F2); es zählt beim Fliegen und beim Gehen.</summary>
    public const float Slowest = 0.1f, Most = 8;

    /// <summary>Höher und tiefer als das fliegt niemand (der Server nimmt nur −64 bis 512 an).</summary>
    public const double Lowest = -32, Highest = 480;

    public static float Clamp(float speed) => float.IsFinite(speed) ? System.Math.Clamp(System.MathF.Round(speed * 10) / 10, Slowest, Most) : 1;

    /// <summary>F3: aus, Fliegen, durch Blöcke und wieder aus.</summary>
    public static FlyMode Next(FlyMode mode) => mode switch { FlyMode.Off => FlyMode.Fly, FlyMode.Fly => FlyMode.NoClip, _ => FlyMode.Off };

    public static bool Is(FlyMode mode) => mode is FlyMode.Off or FlyMode.Fly or FlyMode.NoClip;
}

/// <summary>Alles, was es im Kreativinventar gibt: jeder Gegenstand der Liste mit allen Baustoffen und dazu die gefüllten Eimer.</summary>
public static class CreativeItems
{
    private static IReadOnlyList<ItemDef>? _all;
    private static HashSet<ushort>? _known;

    public static IReadOnlyList<ItemDef> All => _all ??= Build();

    private static HashSet<ushort> Known => _known ??= [.. All.Select(d => d.Id)];

    private static List<ItemDef> Build()
    {
        var list = new List<ItemDef>();
        var seen = new HashSet<ushort>();
        void Add(ushort id)
        {
            if (seen.Add(id)) list.Add(ItemRegistry.Get(id));
        }
        foreach (var d in ItemCatalog.Listed)
        {
            var family = ItemCatalog.Family(d.Id).ToList(); // Treppen, Halbblöcke, Schornsteine und Zäune: jeder Baustoff einzeln
            if (family.Count == 0) Add(d.Id);
            else foreach (ushort id in family) Add(id);
        }
        // Flüssigkeiten gibt es sonst nur aus Fass, Presse und Kuh: hier als voller Eimer
        foreach (var d in ItemRegistry.All)
            if (Barrels.IsBucket(d.Id) && Barrels.LiquidIn(d.Id) != 0) Add(d.Id);
        return list;
    }

    public static bool Offers(ushort id) => Known.Contains(id);

    /// <summary>So kommt es aus dem Kreativinventar: <paramref name="count"/> Stück, höchstens ein Stapel; ein Eimer mit Flüssigkeit ist voll.</summary>
    public static ItemStack Stack(ushort id, int count) =>
        Barrels.IsBucket(id) && Barrels.LiquidIn(id) != 0 ? Barrels.Bucket(Barrels.LiquidIn(id), Barrels.BucketLiters)
            : new ItemStack(id, System.Math.Clamp(count, 1, System.Math.Max(1, ItemRegistry.MaxStack(id))));

    /// <summary>Die Liste zu einem Suchtext (<see cref="ItemCatalog.Matches"/>).</summary>
    public static IEnumerable<ItemDef> Find(string search) => All.Where(d => ItemCatalog.Matches(d, search));
}
