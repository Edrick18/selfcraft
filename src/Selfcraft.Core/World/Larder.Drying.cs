using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>
    /// Trockengestell: zwei Richtungen der Stangen mal vier Arten, mit den Nachbarn in einer Reihe zu stehen (<see cref="Larder.DryRackFor"/>). Die erste
    /// Kennung ist der Gegenstand.
    /// </summary>
    public const ushort DryRack = Larder.DryBlocks, DryRackEnd = DryRack + 8;
}

/// <summary>Stand eines Trockengestells, wie ihn das Spiel beim Anschauen zeigt.</summary>
public enum DryStand : byte
{
    Empty,
    Drying,
    /// <summary>Es trocknet, aber in einem geschlossenen Raum steht die Luft.</summary>
    StillAir,
    /// <summary>Es regnet oder schneit, ein Dach hält das meiste ab.</summary>
    DampAir,
    /// <summary>Regen oder Schnee fällt darauf.</summary>
    Wet,
    Done,
    /// <summary>Es hängt nur noch Verdorbenes daran.</summary>
    Spoiled,
}

/// <summary>
/// Was der Server zu einem Trockengestell meldet: <paramref name="Hours"/> sind die Spielstunden bis zum nächsten fertigen Platz, wenn das Wetter so
/// bleibt; <paramref name="Done"/> Plätze sind fertig. <paramref name="Still"/>: Es steht in einem geschlossenen Raum, dort weht kein Wind.
/// </summary>
public readonly record struct DryView(DryStand Stand, int Hours = 0, int Done = 0, bool Still = false);

/// <summary>Ein Stück, das man trocknen kann, was daraus wird und wie viele Spielstunden es bei gutem Wetter hängt.</summary>
public sealed record DryJob(ushort Raw, ushort Dried, double Hours);

// Trocknen (Steinzeit): ein Gestell aus Ästen, Luft und Sonne, kein Feuer. Der billige und langsame Vorrat: Er hängt am Wetter und hält kürzer als
// Geräuchertes und Gepökeltes. Zahlen vorläufig (Entwurf von Claude)
public static partial class Larder
{
    /// <summary>Blöcke des Trockengestells: die hintere Hälfte des Bereichs „Rauch“.</summary>
    public const ushort DryBlocks = SmokeBlocks + 32;

    private static ModernKind[] DryKinds =>
    [
        new(BlockIds.DryRack, "dry_rack", "Trockengestell")
        {
            Extra = BlockIds.DryRackEnd - BlockIds.DryRack, Container = ContainerKind.DryRack, Hardness = 0.5f, Material = BlockMaterial.Wood,
            Tile = SmokeTiles + SmokeWood, Box = n => (n & 1) == 0 ? ((byte)0, (byte)0, (byte)5, (byte)16, (byte)16, (byte)11) : ((byte)5, (byte)0, (byte)0, (byte)11, (byte)16, (byte)16),
            Tune = (d, _) => d with { NeedsSupport = true },
        },
    ];

    // ---------------- Gestell ----------------

    /// <summary>Zwei Plätze an jeder der beiden Stangen (<see cref="Hooks"/>), an jeden passen zwei Stücke; ein ganzer Fisch braucht einen für sich.</summary>
    public const int PerDryPlace = 2;

    public static bool IsDryRack(ushort id) => id >= BlockIds.DryRack && id < BlockIds.DryRackEnd;

    /// <summary>Richtung der Stangen: 0 längs X, 1 längs Z.</summary>
    public static int DryAxis(ushort id) => id - BlockIds.DryRack & 1;

    /// <summary>Geht die Reihe zur kleineren und zur größeren Koordinate hin weiter?</summary>
    public static (bool Before, bool After) DryRow(ushort id) => ((id - BlockIds.DryRack & 2) != 0, (id - BlockIds.DryRack & 4) != 0);

    public static ushort DryRack(int axis, bool before = false, bool after = false) =>
        (ushort)(BlockIds.DryRack + (axis & 1) + (before ? 2 : 0) + (after ? 4 : 0));

    /// <summary>Der Nachbar in der Reihe, <paramref name="step"/> ist −1 oder 1.</summary>
    public static BlockPos DryNeighbor(BlockPos pos, int axis, int step) => axis == 0 ? pos.Offset(step, 0, 0) : pos.Offset(0, 0, step);

    /// <summary>Das Gestell, wie es hier in seiner Reihe steht: Zwei nebeneinander teilen sich einen Pfosten, ihre Stangen laufen durch.</summary>
    public static ushort DryRackFor(IBlockAccess world, BlockPos pos, int axis)
    {
        bool Joins(int step) => DryNeighbor(pos, axis, step) is var n && world.GetBlock(n.X, n.Y, n.Z) is var id && IsDryRack(id) && DryAxis(id) == axis;
        return DryRack(axis, Joins(-1), Joins(1));
    }

    // ---------------- Wetter ----------------

    /// <summary>Bei so vielen Grad dauert es genau so lang, wie bei <see cref="DryJob.Hours"/> steht.</summary>
    public const double DryTemperature = 15;

    /// <summary>Wie viel schneller warme Luft trocknet: bei 0 °C halb so schnell, bei 30 °C anderthalbmal; auch bei strengem Frost noch ein wenig.</summary>
    public static double DryWarmth(double temperature) => System.Math.Clamp(1 + (temperature - DryTemperature) / 30, 0.2, 1.8);

    /// <summary>So schnell geht es noch in einem geschlossenen Raum, wo die Luft steht, und bei Regen unter einem Dach mit offenen Seiten.</summary>
    public const double DryStillAir = 0.5, DryDampAir = 0.5;

    /// <summary>
    /// Wie schnell es hier trocknet (1 = bei gutem Wetter und 15 °C); 0, wenn Regen oder Schnee darauf fällt. In einem geschlossenen Raum ist es gleich,
    /// was draußen fällt.
    /// </summary>
    public static double DryRate(SmokeSpace space, double temperature, double precipitation) => DryWarmth(temperature) * space switch
    {
        SmokeSpace.Closed => DryStillAir,
        _ when precipitation <= 0 => 1,
        SmokeSpace.Roofed => DryDampAir,
        _ => 0,
    };

    // ---------------- Stücke ----------------

    public const double DryMeatHours = 48, DryFishHours = 36;

    public static readonly IReadOnlyList<DryJob> DryJobs =
    [
        new(ItemIds.RawMeat, ItemIds.DriedMeat, DryMeatHours),
        new(ItemIds.RawPoultry, ItemIds.DriedMeat, DryMeatHours),
        new(ItemIds.RawFillet, ItemIds.DriedFish, DryFishHours),
        .. Fishes.All.Select(f => new DryJob(f.Item, ItemIds.DriedFish, DryFishHours)),
        new(BlockIds.Kelp, ItemIds.DriedKelp, WaterlifeItems.KelpDryHours),
        new(BlockIds.SugarKelp, ItemIds.DriedKelp, WaterlifeItems.KelpDryHours),
        new(ItemIds.DampPowder, ItemIds.DryPowder, GunItems.DryHours), // Fernwaffen: Pulverkuchen auf einem Brettchen
        .. Bowyer.DryJobs, // Bogenbau: geschnitzte Stäbe und geleimte Arme
        .. MeadowItems.DryJobs, // Wiese: Kräuterbündel und Pemmikan
        new(ItemIds.Jelly, Content.LateIds.DriedJelly, Content.LateItems.JellyDryHours),
        .. Content.PantryRules.DryJobs, // Paket Pantry: Kaffee und Kakao
        .. Enumerable.Range(0, Content.DyeingIds.Scents).Select(s => new DryJob((ushort)(Content.DyeingIds.FreshSoap + s), (ushort)(Content.DyeingIds.Soap + s), Content.SoapWorks.RipeHours)), // Seife reift
    ];

    private static readonly Dictionary<ushort, DryJob> DryJobOf = DryJobs.ToDictionary(j => j.Raw);

    public static DryJob? DryJobFor(ushort raw) => DryJobOf.GetValueOrDefault(raw);

    /// <summary>So viele Stücke davon passen an einen Platz.</summary>
    public static int DryLimit(ushort raw) => Fishes.OfItem(raw) is null ? PerDryPlace : 1;

    /// <summary>Was fertig von der Stange kommt: je Stück eines, von einem ganzen Fisch so viele, wie er Filets hat. Ein Stab behält seine Holzart.</summary>
    public static ItemStack Dried(ItemStack raw) => DryJobFor(raw.Id) is not { } job ? raw
        : GunWood.Carries(raw.Id) ? GunWood.With(new(job.Dried, raw.Count), GunWood.Of(raw)) : new(job.Dried, Fishes.OfItem(raw.Id) is null ? raw.Count : raw.Count * FishItems.FilletsOf(raw));

    // ---------------- Haltbarkeit ----------------

    /// <summary>So viele Spieltage hält Getrocknetes (bei Raumluft): halb so lang wie Geräuchertes.</summary>
    public const double DriedMeatDays = 30, DriedFishDays = 20;

    private static (double FreshHours, double TransitionHours, double Rot)? DryKeeps(ushort item) => item switch
    {
        // das letzte Sechstel über wird es zusehends schlechter
        ItemIds.DriedMeat => (DriedMeatDays * 20, DriedMeatDays * 4, 1),
        ItemIds.DriedFish => (DriedFishDays * 20, DriedFishDays * 4, 1),
        _ => null,
    };

    // ---------------- Anschauen ----------------

    /// <summary>„Trocknet, noch 30 Stunden“, „Zu nass zum Trocknen“. Den Stand meldet der Server, am Block allein sieht man ihn nicht.</summary>
    public static string DryText(DryView v)
    {
        string done = v.Done > 0 ? $", {v.Done} fertig" : "";
        return v.Stand switch
        {
            DryStand.Drying => $"Trocknet, noch {HoursText(v.Hours)}{done}",
            DryStand.StillAir => $"Trocknet langsam in stehender Luft, noch {HoursText(v.Hours)}{done}",
            DryStand.DampAir => $"Trocknet langsam unter dem Dach, noch {HoursText(v.Hours)}{done}",
            DryStand.Wet => "Zu nass zum Trocknen" + done,
            DryStand.Done => "Fertig getrocknet",
            DryStand.Spoiled => "Verdorben",
            _ => "Leer",
        };
    }
}
