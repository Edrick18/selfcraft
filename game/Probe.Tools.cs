using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Vintage-Treue 8, Teil 4 im Probelauf: die Kupferwerkzeuge und Spitzhacken aus Bronze, Eisen und Stahl in der Schnellleiste,
/// ausgewählt mit ihrer Haltbarkeit nach dem Wiki; dann baut eine fast abgenutzte Kupferspitzhacke Granit ab, bis sie zerbricht.
/// </summary>
public partial class Probe
{
    private async Task ToolDurability(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.ClearInventoryForTest("Probe");
        await Until(() => Enumerable.Range(0, Inventory.HotbarSize).All(i => s.Client.Inventory[i].IsEmpty), 3, "Schnellleiste leer");
        var tools = new[]
        {
            Metals.Tool(Metal.Copper, MetalTool.Pickaxe), Metals.Tool(Metal.Copper, MetalTool.Axe), Metals.Tool(Metal.Copper, MetalTool.Shovel),
            Metals.Tool(Metal.Copper, MetalTool.Hoe), Metals.Tool(Metal.Copper, MetalTool.Knife), Metals.Tool(Metal.Copper, MetalTool.Hammer),
            Metals.Tool(Metal.Bronze, MetalTool.Pickaxe), Metals.Tool(Metal.Iron, MetalTool.Pickaxe), Metals.Tool(Metal.Steel, MetalTool.Pickaxe),
        };
        for (int i = 0; i < tools.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(tools[i], 1));
        await Until(() => Enumerable.Range(0, tools.Length).All(i => s.Client.Inventory[i].Id == tools[i]), 3, "Werkzeuge in der Schnellleiste");
        Note("Haltbarkeit: " + string.Join(", ", tools.Select(t => ItemRegistry.Describe(new ItemStack(t, 1)))));

        s.Player.Body.Pitch = -0.2;
        s.Client.SelectSlot(0);
        await Seconds(0.5);
        Shot("208_kupferspitzhacke_300");
        s.Client.SelectSlot(8);
        await Until(() => s.Client.Inventory.Selected == 8, 3, "Stahlspitzhacke gewählt");
        await Seconds(0.5);
        Shot("209_stahlspitzhacke_2500");

        // Drei Granitblöcke vor dem Spieler; die Kupferspitzhacke hat noch 3 von 300
        var stones = Enumerable.Range(0, 3).Select(i => feet.Offset(2, i, 0)).ToArray();
        server.SetBlocks([.. stones.Select(p => (p, BlockIds.Granite))]);
        await Until(() => stones.All(p => s.Client.World.GetBlock(p) == BlockIds.Granite), 3, "Granitsäule");
        ushort pick = tools[0];
        server.SetSlotForTest("Probe", 0, new ItemStack(pick, 1, 297));
        await Until(() => s.Client.Inventory[0] is { Data: 297 } st && st.Id == pick, 3, "fast abgenutzt");
        s.Client.SelectSlot(0); // erst nach dem neuen Inventar, das die Wahl des Servers mitbringt
        await Until(() => s.Client.Inventory.Selected == 0, 3, "Spitzhacke gewählt");
        await AimAt(s, stones[1], 8, 8, 8);
        await Seconds(0.5);
        Shot("210_kupferspitzhacke_3_von_300");
        for (int i = 0; i < 3; i++)
        {
            s.Client.RequestBreak(stones[i]);
            int k = i;
            await Until(() => s.Client.World.GetBlock(stones[k]) == BlockIds.Air, 3, $"Granit {k + 1} abgebaut");
        }
        await Until(() => s.Client.Inventory[0].IsEmpty, 3, "Spitzhacke nach dem 300. Block zerbrochen");
        Note("Kupferspitzhacke nach drei Blöcken zerbrochen");
        await Seconds(0.5);
        Shot("211_spitzhacke_zerbrochen");

        server.ClearInventoryForTest("Probe");
        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }
}
