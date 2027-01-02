using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Items;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Animals;

// Draht- und Weidezäune im Paket Animals: Rollen, Litze, Isolatoren, Warnschild, Zäune, Tore und Weidezaungeräte.
public sealed partial class AnimalPack
{
    private static IEnumerable<ItemDef> PastureItems()
    {
        int t = PastureArt.First;
        return
        [
            new(PastureIds.Wire, "fence_wire", "Zaundraht", t + PastureArt.Coil),
            new(PastureIds.MeshRoll, "chain_link", "Maschendraht", t + PastureArt.Mesh),
            new(PastureIds.BarbedWire, "barbed_wire", "Stacheldraht", t + PastureArt.Barb),
            new(PastureIds.Tape, "fence_tape", "Weidelitze", t + PastureArt.Tape),
            new(PastureIds.Knob, "fence_insulator", "Zaunisolator", t + PastureArt.Porcelain),
            new(PastureIds.Sign, "fence_sign", "Warnschild", t + PastureArt.Sign),
        ];
    }

    /// <summary>So viel Zaundraht zieht die Drahtzieherei aus einem Eisenbarren, und so viele Felder Zaun gibt ein Rezept (vorläufig).</summary>
    public const int WirePerIngot = 8, FencesPerCraft = 16;

    public static IEnumerable<MachineRecipe> WireRecipes() => [new(ContainerKind.WireDrawer, Metals.Ingot(Metal.Iron), PastureIds.Wire, WirePerIngot, 4)];

    private static IEnumerable<Recipe> PastureRecipes()
    {
        int no = PastureIds.FirstRecipe;
        const ushort wire = PastureIds.Wire, mesh = PastureIds.MeshRoll, barbed = PastureIds.BarbedWire, tape = PastureIds.Tape, knob = PastureIds.Knob;
        ushort log = Core.Items.Recipes.AnyLog, tube = ItemIds.SteelTube, nails = Nails.Of(Metal.Iron), plate = ItemIds.IronPlate;

        yield return new(no++, new ItemStack(mesh, 4), [wire, wire, wire, wire], ToolKind.Hammer) { Shape = "#T#/#_#", Amounts = [2, 2, 2, 2] };
        yield return new(no++, new ItemStack(barbed, 4), [wire, wire], ToolKind.Hammer) { Shape = "#T#", Amounts = [3, 3] };
        yield return new(no++, new ItemStack(tape, 8), [ItemIds.Cordage, ItemIds.CopperWire, ItemIds.Cordage]) { Shape = "###", Amounts = [2, 1, 2] };
        yield return new(no++, new ItemStack(knob, 8), [ItemIds.Quartz, nails]) { Shape = "#/#" };
        yield return new(no++, new ItemStack(PastureIds.Sign, 2), [plate, ItemIds.DyeOf(Dye.Yellow), nails]) { Shape = "#/#/#" };

        ushort[] spans = [wire, mesh, barbed, tape];
        foreach (bool steel in new[] { false, true })
        {
            ushort post = steel ? tube : log;
            for (int k = 0; k < 4; k++)
            {
                var kind = (WireKind)k;
                yield return kind == WireKind.Strand
                    ? new(no++, new ItemStack(PastureIds.Fence(kind, steel), FencesPerCraft), [post, tape, post, knob, knob], ToolKind.Hammer) { Shape = "###/#T#", Amounts = [1, 4, 1, 3, 3] }
                    : new(no++, new ItemStack(PastureIds.Fence(kind, steel), FencesPerCraft), [post, spans[k], post], ToolKind.Hammer) { Shape = "###/_T_", Amounts = [1, 4, 1] };
                yield return kind == WireKind.Strand
                    ? new(no++, new ItemStack(PastureIds.Gate(kind, steel), 2), [post, post, knob, tape, knob], ToolKind.Hammer) { Shape = "#T#/###", Amounts = [1, 1, 2, 1, 2] }
                    : new(no++, new ItemStack(PastureIds.Gate(kind, steel), 2), [post, post, tube, spans[k], tube], ToolKind.Hammer) { Shape = "#T#/###" };
            }
        }
        yield return new(no++, new ItemStack(PastureIds.Energizer, 1), [plate, ItemIds.Coil, plate, knob, ItemIds.CopperWire, knob]) { Shape = "###/###", Amounts = [1, 2, 1, 1, 2, 1] };
        yield return new(no, new ItemStack(PastureIds.SolarEnergizer, 1), [ItemIds.Glass, ItemIds.SiliconWafer, PastureIds.Energizer, ItemIds.CopperWire]) { Shape = "##/##", Amounts = [1, 2, 1, 2] };
    }

    private static (int Size, ushort[] Items)[] PastureStacks => [(16, [PastureIds.Energizer, PastureIds.SolarEnergizer])];

    private static string? PastureSource(ushort id) => id switch
    {
        PastureIds.Wire => "Zieht die Drahtzieherei aus Eisenbarren. Aus ihm werden Drahtzäune, Maschendraht und Stacheldraht",
        PastureIds.MeshRoll => "Aus Zaundraht geflochten, für Maschendrahtzäune und ihre Tore",
        PastureIds.BarbedWire => "Aus Zaundraht gedreht, für Stacheldrahtzäune und ihre Tore",
        PastureIds.Tape => "Schnur mit Kupferdraht darin: Sie leitet den Strom am Weidezaun",
        PastureIds.Knob => "Hält die Litze am Pfosten, ohne dass der Strom in den Boden geht",
        PastureIds.Sign => "Hängst du mit Rechtsklick an einen Weidezaun",
        _ => null,
    };

    public override JsonNode? SaveWorld(GameServer server) => server.SavePasture();

    public override void LoadWorld(GameServer server, JsonElement data) => server.LoadPasture(data);
}
