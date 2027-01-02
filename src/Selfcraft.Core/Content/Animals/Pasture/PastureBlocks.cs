using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using A = Selfcraft.Core.Content.Animals.PastureArt;

namespace Selfcraft.Core.Content.Animals;

/// <summary>Die Blöcke der Draht- und Weidezäune. Die Geräte sind wie die der Moderne beschrieben (<see cref="ModernKind"/>), damit sie am Stromnetz hängen wie jedes andere.</summary>
public static class PastureBlocks
{
    /// <summary>Körper eines Geräts, das nach Norden zeigt (Bedienseite nach Süden), in Pixeln.</summary>
    private static readonly GateBox Case = new(3, 0, 3, 13, 15, 11);

    private static (byte, byte, byte, byte, byte, byte) Frame(int n) => Gates.Turn(n & 3, Case) is var b ? (b.X0, b.Y0, b.Z0, b.X1, b.Y1, b.Z1) : default;

    public static readonly ModernKind[] Kinds =
    [
        new(PastureIds.Energizer, "fence_energizer", "Weidezaungerät")
        {
            Faced = true, HasOn = true, OnName = "Weidezaungerät (tickt)", Part = ElectricPart.Device, Render = RenderKind.Pipe, Solid = false, Hardness = 0.8f, Tile = A.Shell, Box = Frame,
        },
        new(PastureIds.SolarEnergizer, "fence_energizer_solar", "Solar-Weidezaungerät")
        {
            Faced = true, HasOn = true, OnName = "Solar-Weidezaungerät (tickt)", Render = RenderKind.Pipe, Solid = false, Hardness = 0.8f, Tile = A.Shell, Box = Frame,
        },
    ];

    public static ModernKind? KindAt(ushort id) => !PastureIds.IsDevice(id) ? null : Kinds[PastureIds.IsSolar(id) ? 1 : 0];

    private static readonly (string Key, string Fence, string Gate)[] Names =
    [
        ("wire", "Drahtzaun", "Drahttor"), ("mesh", "Maschendrahtzaun", "Maschendrahttor"), ("barbed", "Stacheldrahtzaun", "Stacheldrahttor"), ("strand", "Weidezaun", "Torgriff"),
    ];

    /// <summary>Alle Blöcke in der Reihenfolge ihrer Kennungen; <paramref name="tiles"/> ist die erste Kachel (<see cref="PastureArt"/>).</summary>
    public static IEnumerable<BlockDef> All(int tiles)
    {
        (string Key, string Name, int Tile, BlockMaterial Material, float Hardness) Of(int k, bool gate)
        {
            var (key, fence, door) = Names[k / 2];
            bool steel = (k & 1) != 0;
            return ($"{key}_{(gate ? "gate" : "fence")}{(steel ? "_steel" : "")}", (gate ? door : fence) + (steel ? " mit Stahlpfosten" : ""), tiles + (steel ? A.Zinc : A.Post),
                steel ? BlockMaterial.Stone : BlockMaterial.Wood, steel ? 1.6f : 0.8f);
        }

        for (int k = 0; k < 8; k++)
        {
            var (key, name, tile, material, hardness) = Of(k, gate: false);
            yield return Wire((ushort)(PastureIds.Fences + k), key, name, tile, material, hardness);
        }
        for (int k = 0; k < 2; k++)
        {
            var (_, name, tile, material, hardness) = Of(6 + k, gate: false);
            yield return Wire((ushort)(PastureIds.Signed + k), k == 0 ? "strand_fence_sign" : "strand_fence_sign_steel", name + ", Warnschild", tile, material, hardness)
                with { Drop = (ushort)(PastureIds.Fences + 6 + k) };
        }
        for (int k = 0; k < 8; k++)
        {
            var (key, name, tile, material, hardness) = Of(k, gate: true);
            foreach (var d in BlockRegistry.FenceGateStates((ushort)(PastureIds.Gates + k * Gates.FenceGateStates), Gates.FenceGateStates, 0, key, name, tile, material, hardness)) yield return d;
        }
        foreach (var kind in Kinds)
            for (int n = 0; n < kind.States; n++)
                yield return new((ushort)(kind.First + n), n == 0 ? kind.Key : $"{kind.Key}_{n}", n >= 4 ? kind.OnName! : kind.Name, kind.Render, kind.Solid, kind.Hardness, kind.First, tiles + kind.Tile,
                    tiles + kind.Tile, tiles + kind.Tile) { Interactable = true, Material = kind.Material, ItemTile = tiles + kind.Tile, Box = Frame(n), NeedsSupport = true };
    }

    private static BlockDef Wire(ushort id, string key, string name, int tile, BlockMaterial material, float hardness) =>
        new(id, key, name, RenderKind.Pipe, true, hardness, id, tile, tile, tile) { Material = material, Box = (1, 0, 1, 15, 16, 15) };

    // ---------------- Texte ----------------

    /// <summary>Kurztext der Geräte im Nachschlagewerk.</summary>
    public static string Help(ushort id) => id == PastureIds.Energizer
        ? $"Gibt der Litze eines Weidezauns Strom, {PastureRules.Watts:0} W aus dem Netz oder einem Akku. Setze es neben den Zaun. Rechtsklick zeigt die Spannung, mit Umschalt schaltest du es aus und ein"
        : $"Gibt der Litze eines Weidezauns Strom, ganz ohne Kabel. Sein Akku reicht {PastureRules.SolarHours / 24:0.#} Tage und lädt unter freiem Himmel. Rechtsklick zeigt Spannung und Ladung";

    /// <summary>Was das Schild beim Anvisieren sagt.</summary>
    public static string Info(ushort id) => Modern.IsOn(id) ? "tickt" : "aus";

    /// <summary>Was ein Draht- oder Weidezaun kann, auch sein Tor.</summary>
    public static string WireHelp(ushort id) => PastureIds.WireOf(id) switch
    {
        WireKind.Plain => "Günstig für lange Strecken. Hält Vieh und Monster; kleine Tiere, Wölfe und Hunde schlüpfen hindurch, auch Pfeile und Kugeln",
        WireKind.Mesh => "Hält alle Tiere, auch die kleinen, und fängt Pfeile und Kugeln ab. Man sieht hindurch",
        WireKind.Barbed => "Kratzt jeden, der dagegen drückt. Die meisten Raubtiere lassen davon ab, aber nicht alle",
        _ => "Mit einem Weidezaungerät bekommt jedes größere Tier einen Schlag und hält danach Abstand. Ohne Strom ist er nur eine Schnur",
    };
}
