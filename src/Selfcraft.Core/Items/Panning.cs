using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Waschpfanne wie in Vintage Story (Vintage-Treue 7, Teil 2): aus Holz, ein Stamm und das Messer im Raster, nutzt sich nicht ab.
/// Mit der leeren Pfanne Rechtsklick auf Sand oder Kies nimmt den Block auf; im Wasser stehend die rechte Taste halten wäscht einen
/// Durchgang aus. Ein Block reicht für <see cref="Passes"/> Durchgänge, jeder kostet <see cref="SatietyPerPass"/> Sättigung und gibt
/// höchstens einen Fund. Was darin ist, hängt davon ab, wo der Sand herkam: Metall und Kohle werden häufiger, je höher die Stufe des
/// Erzes dort ist (<see cref="World.OreTraces"/>), und schwere Körner am Boden der Pfanne zeigen es (Panning.Grains.cs).
/// </summary>
public static partial class Panning
{
    /// <summary>So viele Durchgänge gibt ein Block Sand oder Kies (Vintage Story: 8 Schichten).</summary>
    public const int Passes = 8;

    /// <summary>So lange dauert ein Durchgang (Vintage Story: etwa 40 s je Block).</summary>
    public const double Seconds = 5.0;

    /// <summary>Sättigung je Durchgang (Vintage Story: 5).</summary>
    public const float SatietyPerPass = 5;

    public static bool IsPan(ushort id) => id is ItemIds.WashPan || IsFilled(id);

    public static bool IsFilled(ushort id) => id is ItemIds.WashPanSand or ItemIds.WashPanGravel or ItemIds.WashPanBones;

    /// <summary>Die Pfanne gefüllt mit dem Block, oder 0, wenn er nicht hineinpasst.</summary>
    public static ushort FilledWith(ushort block) => block switch
    {
        _ when MoreSands.IsSand(block) => ItemIds.WashPanSand,
        _ when MoreSands.IsCleanGravel(block) => ItemIds.WashPanGravel,
        MoreEarth.BonySoil => ItemIds.WashPanBones,
        _ => 0,
    };

    /// <summary>
    /// Was in Knochenerde steckt, je Durchgang (Vintage Story: pan.json, bonysoil; ohne die Fundsachen der Geschichte). Mit den Lagern der Gegend hat das
    /// nichts zu tun.
    /// </summary>
    public static readonly (ushort Item, double Chance)[] Bones =
    [
        (ItemIds.Bone, 0.3), (ItemIds.FlaxFibers, 0.15), (ItemIds.FlintArrowhead, 0.1), (ItemIds.CopperArrowhead, 0.05),
        (Content.OreIds.Emerald, 0.01), (Content.OreIds.Peridot, 0.01), (Content.OreIds.Diamond, 0.007), (ItemIds.GoldNugget, 0.01), (Content.OreIds.SilverNugget, 0.01),
    ];

    /// <summary>Was überall gleich oft im Sand liegt (je Durchgang): loser Stein 1/5, Feuerstein 1/9,09, Ton und Quarz 1/33,33.</summary>
    private static readonly (ushort Item, double Chance)[] Common =
    [
        (ItemIds.StoneChunk, 1 / 5.0),
        (ItemIds.Flint, 1 / 9.09),
        (ItemIds.ClayBall, 1 / 33.33),
        (ItemIds.Quartz, 1 / 33.33),
    ];

    /// <summary>
    /// Was aus einem Lager stammt: der Fund, sein Platz in <see cref="OreScan.Kinds"/> und die Chance je Durchgang bei Stufe 0 bis
    /// <see cref="OreTraces.MaxLevel"/>. Kupfer findet sich auch ohne Lager so oft wie in Vintage Story, sonst käme man mancherorts kaum aus der Steinzeit; Eisenerz und
    /// Steinkohle gibt es nur, wo wirklich etwas liegt. Chromit und Bleiglanz fehlen mit Absicht: Ihre Körner sind zu sehen, aber zu fein, sonst käme man
    /// ohne die Spitzhacke daran, die sie verlangen. Zahlen vorläufig (Entwurf von Claude).
    /// </summary>
    private static readonly (ushort Item, int Ore, double[] Chance)[] Heavy =
    [
        (ItemIds.CopperNugget, OreScan.Copper, [1 / 6.67, 0.17, 0.19, 0.22, 0.25, 0.28]),
        (ItemIds.IronOreChunk, OreScan.Iron, [0, 0.01, 0.025, 0.045, 0.07, 0.10]),
        (ItemIds.Coal, OreScan.Coal, [0, 0.01, 0.02, 0.035, 0.05, 0.07]),
        (ItemIds.Cassiterite, OreScan.Tin, [1 / 5000.0, 0.004, 0.01, 0.02, 0.035, 0.05]),
        (ItemIds.GoldNugget, OreScan.Gold, [1 / 250.0, 0.006, 0.01, 0.015, 0.022, 0.03]),
        (ItemIds.Sphalerite, OreScan.Zinc, [0, 0.004, 0.01, 0.02, 0.035, 0.05]),
        (ItemIds.Bismuthinite, OreScan.Bismuth, [0, 0.003, 0.008, 0.015, 0.025, 0.035]),
    ];

    /// <summary>Die Fundtabelle eines Durchgangs bei diesen Stufen (Reihenfolge wie <see cref="OreScan.Kinds"/>; leer = nirgends eine Spur).</summary>
    public static (ushort Item, double Chance)[] Chances(ReadOnlySpan<byte> levels)
    {
        var list = new List<(ushort, double)>(Common);
        foreach (var (item, ore, chance) in Heavy)
            if (chance[LevelOf(levels, ore)] is > 0 and var c) list.Add((item, c));
        list.AddRange(Content.DecoJewels.PanLoot); // hinten: die übrigen Funde behalten ihre Stellen
        return [.. list];
    }

    /// <summary>Stufe eines Erzes; ohne Angabe oder „unbekannt“ gilt keine Spur.</summary>
    private static int LevelOf(ReadOnlySpan<byte> levels, int ore) => ore < levels.Length && levels[ore] <= OreTraces.MaxLevel ? levels[ore] : 0;

    /// <summary>Fundtabelle, wo weit und breit kein Lager liegt (auch für Pfannen aus alten Spielständen, die nicht wissen, woher ihr Sand ist).</summary>
    public static readonly (ushort Item, double Chance)[] Table = Chances([]);

    /// <summary>Fund eines Durchgangs, wo keine Spur ist, oder leer.</summary>
    public static ItemStack Roll(Random rng) => Roll(rng, []);

    /// <summary>Fund eines Durchgangs mit Sand von einer Stelle mit diesen Stufen, oder leer.</summary>
    public static ItemStack Roll(Random rng, ReadOnlySpan<byte> levels) => RollFrom(rng, Chances(levels));

    /// <summary>Fund eines Durchgangs aus dieser Tabelle, oder leer.</summary>
    public static ItemStack RollFrom(Random rng, (ushort Item, double Chance)[] table)
    {
        double u = rng.NextDouble();
        foreach (var (item, chance) in table)
        {
            if (u < chance) return new ItemStack(item, 1);
            u -= chance;
        }
        return ItemStack.Empty;
    }

    /// <summary>Kann hier gewaschen werden? Die Füße oder der Block darunter müssen im Wasser stehen.</summary>
    public static bool InWater(ushort feet, ushort below) => BlockRegistry.IsLiquid(feet) || BlockRegistry.IsLiquid(below);
}
