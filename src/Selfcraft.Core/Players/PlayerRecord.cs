using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Players;

/// <summary>Womit man unterwegs war.</summary>
public enum TravelWay : byte { Walk, Run, Sneak, Swim, Boat, Rail, Ride, Fly }

/// <summary>Wann eine Epoche erreicht war: Spieltag (<see cref="Time.GameCalendar.TotalDays"/>) und Spielzeit in Sekunden.</summary>
public sealed record EpochMark(double Day, double Seconds);

/// <summary>
/// Was ein Spieler in dieser Welt getan hat. Der Server zählt mit und legt es zu den Spielerdaten; es verändert nichts am Spiel. Arten stehen mit ihrem Namen als
/// Text darin, damit ein Stand auch dann noch lädt, wenn eine Art einmal anders heißt oder fehlt.
/// </summary>
public sealed class PlayerRecord
{
    /// <summary>Seit diesem Spieltag wird gezählt: der erste Beitritt oder, in Welten von früher, der erste seit es die Statistik gibt.</summary>
    public double Since { get; set; }

    /// <summary>Spielzeit in echten Sekunden.</summary>
    public double Seconds { get; set; }

    /// <summary>Spieltage, die vergangen sind, während man da war.</summary>
    public double Days { get; set; }

    /// <summary>Wege in Blöcken je <see cref="TravelWay"/>.</summary>
    public Dictionary<string, double> Ways { get; set; } = [];

    public long Broken { get; set; }
    public long Placed { get; set; }
    public long Made { get; set; }
    public long Fish { get; set; }
    public long Harvested { get; set; }

    /// <summary>Erlegtes je <see cref="EntityKind"/>.</summary>
    public Dictionary<string, int> Kills { get; set; } = [];

    /// <summary>Tode je Ursache (<see cref="Server.DamageCause"/>).</summary>
    public Dictionary<string, int> Deaths { get; set; } = [];

    /// <summary>Erreichte Epochen (<see cref="Epoch"/>).</summary>
    public Dictionary<string, EpochMark> Epochs { get; set; } = [];

    /// <summary>Weiter bewegt sich niemand in einem Takt: Was darüber liegt, war ein Versetzen (Tod, Befehl, Versetzer), kein Weg.</summary>
    public const double LongestStep = 4;

    public static PlayerRecord Begin(double day)
    {
        var record = new PlayerRecord { Since = day };
        record.Reach(Epoch.Stone, day);
        return record;
    }

    public void Travel(TravelWay way, double blocks)
    {
        if (blocks is > 0.001 and < LongestStep) Ways[way.ToString()] = Way(way) + blocks;
    }

    public double Way(TravelWay way) => Ways.GetValueOrDefault(way.ToString());

    public void Killed(EntityKind kind) => Count(Kills, kind.ToString());

    public void Died(Server.DamageCause cause) => Count(Deaths, cause.ToString());

    private static void Count(Dictionary<string, int> into, string what) => into[what] = into.GetValueOrDefault(what) + 1;

    /// <returns>Ob sie jetzt zum ersten Mal erreicht ist.</returns>
    public bool Reach(Epoch epoch, double day) => Epochs.TryAdd(epoch.ToString(), new EpochMark(day, Seconds));

    public EpochMark? Reached(Epoch epoch) => Epochs.GetValueOrDefault(epoch.ToString());

    /// <summary>
    /// Die Epoche, für die dieses Ding steht; null, wenn es sie in mehreren gibt. Erreicht ist sie, sobald man so etwas zum ersten Mal selbst herstellt oder aufstellt;
    /// ein Fund aus einer Truhe zählt nicht.
    /// </summary>
    public static Epoch? EpochOf(ushort id)
    {
        if (id == 0) return null;
        if (Content.LateIds.EpochOf(id) is { } late) return late;
        if (Content.VariantIds.EpochOf(id) is { } variant) return variant;
        if (Modern.GroupOf(id) is ModernGroup.Chips or ModernGroup.Controls or ModernGroup.Estate or ModernGroup.Cells or ModernGroup.Outfit) return Epoch.Modern;
        if (Electrics.Is(id)) return Epoch.Electric;
        if (Steam.IsBoiler(id) || Steam.IsHammer(id) || Facings.Base(id) is BlockIds.SteamEngine or BlockIds.SteamEngineLit) return Epoch.Industry;
        if (ToolMaterials.Of(id) is ({ } metal, _)) return EpochOf(metal);
        if (Nails.MetalOf(id) is { } nail) return EpochOf(nail);
        if (Draft.HasWorksShaft(id) || Draft.IsGin(id)) return Epoch.Bronze; // Göpel, Schöpfrad und Pochwerk
        if (Facings.Base(id) == BlockIds.Millstone) return null; // eine Handmühle dreht man schon in der Steinzeit
        return Mechanics.IsMechanical(id) ? Epoch.Mechanics : null;
    }

    /// <summary>Gold und Silber sagen nichts: Man findet sie gediegen.</summary>
    private static Epoch? EpochOf(Metal metal) => metal switch
    {
        Metal.Gold or Metal.Silver => null,
        _ => ToolMaterials.All.FirstOrDefault(m => m.Metal == metal)?.Epoch,
    };
}
