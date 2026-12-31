using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Schilde für die Nebenhand: drei Größen aus Holz und den vier Metallen. Größer hält mehr ab und länger, bremst beim Blocken aber
/// stärker. Der Rundschild fängt so viel ab wie in Vintage Story, Buckler und Turmschild drei und fünf Viertel davon. Haltbarkeit wie dort:
/// der geflochtene Buckler wie der Grobschild, der Metallbuckler (Holz und Barren) wie der Rundschild aus Holz und Metall, der
/// Metallrundschild wie der Metallschild, beide mit dem Zuschlag des Metalls; der Turmschild (den es dort nicht gibt) hält ein Viertel
/// länger als der Rundschild. Das Tempo ist ein eigener Wert.
/// </summary>
public static class Shields
{
    public static readonly ShieldSize[] Sizes = [ShieldSize.Buckler, ShieldSize.Round, ShieldSize.Tower];

    /// <summary>Die Werkstoffe in der Reihenfolge der Kennungen; null heißt Holz.</summary>
    public static readonly Metal?[] Stuffs = [null, Metal.Copper, Metal.Bronze, Metal.Iron, Metal.Steel, Metal.BismuthBronze, .. MetalItems.ArmorMetals];

    /// <summary>So viele Gegenstände (und Kacheln) gibt es.</summary>
    public static readonly int NewItems = Stuffs.Length * Sizes.Length;

    /// <summary>
    /// So viele davon liegen ab <see cref="ItemIds.Shield0"/> (Holz und die vier ersten Metalle). Dahinter kommen die Materialien: Die Schilde aus
    /// Wismutbronze liegen im Paket Erze, die übrigen in der Gruppe Metall (<see cref="MetalItems"/>).
    /// </summary>
    private const int FirstRow = 15, OresEnd = 18;

    private static readonly (string Key, string Word, float Size, float Walk)[] BySize =
    [
        ("buckler", "buckler", 0.75f, 1),
        ("round_shield", "rundschild", 1, 0.85f),
        ("tower_shield", "turmschild", 1.25f, 0.6f),
    ];

    private static readonly (string Key, string Word, float Flat, float FlatShot, int Buckler, int Round, int Tower)[] ByStuff =
    [
        ("wood", "Holz", 3, 3, 80, 120, 200),
        ("copper", "Kupfer", 4, 6, 300, 450, 560),
        ("bronze", "Bronze", 4.5f, 7, 320, 470, 590),
        ("iron", "Eisen", 5, 10, 360, 510, 640),
        ("steel", "Stahl", 5.5f, 12, 420, 570, 710),
        ("bismuthbronze", "Wismutbronze", 4.5f, 7, 340, 490, 610), // wie Bronze, 20 haltbarer (Vintage Story, durabilityGains)
        // Zuschläge wie dort: Schwarzbronze 30, Meteoreisen 90, Silber −40, Gold −50 auf den Schild aus Kupfer
        ("blackbronze", "Schwarzbronze", 4.75f, 8, 330, 480, 600),
        ("meteoriciron", "Meteoreisen", 5.25f, 11, 390, 540, 675),
        ("silver", "Silber", 4, 6, 260, 410, 510),
        ("gold", "Gold", 4, 6, 250, 400, 500),
    ];

    /// <summary>Der Schild dieser Größe aus diesem Werkstoff (null heißt Holz).</summary>
    public static ushort Of(Metal? metal, ShieldSize size) => IdAt(System.Array.IndexOf(Stuffs, metal) * Sizes.Length + (int)size);

    /// <summary>Der Schild an Stelle <paramref name="index"/> (auch die Reihenfolge der Kacheln).</summary>
    public static ushort IdAt(int index) => (ushort)(index < FirstRow ? ItemIds.Shield0 + index : index < OresEnd ? Content.OreIds.BismuthShield0 + index - FirstRow : MetalItems.Shield0 + index - OresEnd);

    /// <summary>
    /// Die Blockregel, für Server und Spiel dieselbe: Umschalt gehalten, ein Schild in der Nebenhand und in der Haupthand nichts,
    /// das beide Hände braucht (auch keine Armbrust). Gibt den blockenden Schild zurück, sonst null.
    /// </summary>
    public static ShieldInfo? Blocking(bool sneak, ushort offHand, ushort held) => sneak ? Carried(offHand, held) : null;

    /// <summary>Der Schild am Arm, auch wenn er gerade nicht erhoben ist, sonst null: Wer beide Hände an der Waffe hat, trägt keinen.</summary>
    public static ShieldInfo? Carried(ushort offHand, ushort held) => ItemRegistry.Shield(offHand) is { } shield && !NeedsBothHands(held) ? shield : null;

    /// <summary>
    /// So oft fängt der Schild einen Angriff ab: hängend, erhoben, und erhoben gegen ein Geschoss. Verfehlt er ihn, trifft der ganze Schaden auf
    /// die Rüstung. Wie in Vintage Story.
    /// </summary>
    public const double ChanceHanging = 0.2, ChanceRaised = 0.9, ChanceShot = 1;

    /// <summary>So weit zu jeder Seite deckt ein Schild, und so nah muss der Blick kommen, wenn der Angriff steiler als <see cref="Steep"/> von oben oder unten kommt (Bogenmaß).</summary>
    public const double HalfAngle = System.Math.PI / 3, SteepAngle = System.Math.PI / 6, Steep = 65 * System.Math.PI / 180;

    /// <summary>
    /// Deckt der Schild diesen Angriff? <paramref name="toAttacker"/>: vom Verteidiger zum Angreifer. Gewöhnlich zählt nur, wohin man sich gedreht
    /// hat; kommt es von steil oben oder unten, muss der Blick dorthin gehen.
    /// </summary>
    public static bool Covers(double yaw, double pitch, Math.Vec3d toAttacker)
    {
        double far = System.Math.Sqrt(toAttacker.X * toAttacker.X + toAttacker.Z * toAttacker.Z);
        double rise = System.Math.Atan2(toAttacker.Y, far);
        if (System.Math.Abs(rise) > Steep) return System.Math.Abs(pitch - rise) < SteepAngle;
        // Blickrichtung wie im Spiel: (−sin, −cos)
        return far < 0.01 || (-System.Math.Sin(yaw) * toAttacker.X - System.Math.Cos(yaw) * toAttacker.Z) / far > System.Math.Cos(HalfAngle);
    }

    /// <summary>So viel Schaden fängt der Schild von einem Angriff ab, den er deckt; <paramref name="roll"/> in 0 bis 1 entscheidet, ob er ihn erwischt.</summary>
    public static float Catches(ShieldInfo shield, bool raised, bool shot, double roll) =>
        roll < (!raised ? ChanceHanging : shot ? ChanceShot : ChanceRaised) ? shot ? shield.FlatShot : shield.Flat : 0;

    public static bool NeedsBothHands(ushort held) =>
        ItemRegistry.Tool(held) is { } tool && (ToolForms.IsTwoHanded(tool) || tool.Kind == ToolKind.Crossbow);

    /// <summary>Die Schilde der ersten Reihe; <paramref name="later"/>: die übrigen, die das Paket Erze meldet.</summary>
    internal static IEnumerable<ItemDef> Defs(bool later = false) => Defs(later ? FirstRow : 0, later ? OresEnd : FirstRow);

    /// <summary>Die Schilde der Gruppe Metall.</summary>
    internal static IEnumerable<ItemDef> MetalGroupDefs() => Defs(OresEnd, NewItems);

    private static IEnumerable<ItemDef> Defs(int from, int to)
    {
        for (int m = 0; m < Stuffs.Length; m++)
            foreach (var size in Sizes)
            {
                int index = m * Sizes.Length + (int)size;
                if (index < from || index >= to) continue;
                var s = BySize[(int)size];
                var stuff = ByStuff[m];
                var info = new ShieldInfo(size, Stuffs[m], s.Size * stuff.Flat, s.Size * stuff.FlatShot,
                    size == ShieldSize.Buckler ? stuff.Buckler : size == ShieldSize.Round ? stuff.Round : stuff.Tower, s.Walk);
                ushort id = Of(Stuffs[m], size);
                yield return new ItemDef(id, $"{stuff.Key}_{s.Key}", stuff.Word + s.Word,
                    BlockRegistry.TileShields0 + index, Shield: info);
            }
    }
}
