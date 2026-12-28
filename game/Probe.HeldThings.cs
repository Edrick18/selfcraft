using System;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Dinge ohne eigene Werkzeugform in der Hand, dazu der Kescher am Boden, alle Falter im Fach und Fischtrophäen an der Wand.</summary>
public partial class Probe
{
    private async Task HeldThings(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.SetBlocks([.. from a in Enumerable.Range(-6, 8) from sd in Enumerable.Range(-5, 11) from up in Enumerable.Range(-1, 6)
            select (feet.Offset(a, up, sd), up < 0 ? BlockIds.Granite : BlockIds.Air)]);
        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Yaw = MathF.PI / 2;
        s.Player.Body.Pitch = -0.15;
        await Seconds(0.5);

        // je eine Probe jeder Art zu halten: Stäbe, Gefäße, Kleines aus der Blockwelt
        string[] names =
        [
            "Stock", "Knochen", "Knochenpfeil", "Eisenbolzen", "Langstab", "Holzeimer", "Erzbombe", "Hebel", "Kürbis", "Bienenkorb", "Lederrucksack", "Seestern",
            "Flussmuscheln", "Legenest", "Brotbrett", "Werkkrug",
        ];
        int n = 0;
        var missing = new System.Collections.Generic.List<string>();
        foreach (var name in names)
        {
            // Gegenstände vor gleichnamigen Blöcken (hingestellter Eimer, gewachsener Pilz), denn die hält niemand
            var def = ItemRegistry.All.Where(d => d.Name == name).OrderBy(d => BlockRegistry.Exists(d.Id) ? 1 : 0).FirstOrDefault()
                ?? ItemRegistry.All.FirstOrDefault(d => d.Name.Contains(name, StringComparison.OrdinalIgnoreCase));
            if (def is null) { missing.Add(name); continue; }
            server.ClearInventoryForTest("Probe");
            server.SetSlotForTest("Probe", 0, new ItemStack(def.Id, 1));
            await Until(() => s.Client.Inventory[0].Id == def.Id, 3, $"{name} im Fach");
            s.Client.SelectSlot(0);
            await Seconds(0.3); // Angeln und Waffen zeigen eigene Gestelle statt des Gegenstands
            await Seconds(0.6);
            Shot($"ding_{n++:00}_{name.ToLowerInvariant().Replace(' ', '_')}");
        }
        Note($"Nicht gefunden: {string.Join(", ", missing)}");

        // der Kescher am Boden: allein und neben einer Axt, der Beutel liegt flach unter dem Reif
        ItemStack net = new(ItemIds.ButterflyNet, 1), axe = new(ItemRegistry.All.First(d => ItemRegistry.Tool(d.Id)?.Kind == ToolKind.Axe).Id, 1);
        (BlockPos At, ushort, ItemStack[])[] places = [(feet.Offset(-3, 0, -1), (ushort)0, [net]), (feet.Offset(-3, 0, 1), (ushort)0, [net, axe])];
        await Lay(s, places);
        s.Hud.Visible = false;
        for (int i = 0; i < places.Length; i++)
        {
            var at = places[i].At.Center;
            await Closeup(s, () => (s.Renderer.ToLocal(at + new Vec3d(1.0, 0.7, 0.5)), s.Renderer.ToLocal(at + new Vec3d(0, -0.45, 0))), $"boden_{i}", 46, 0.4);
        }
        s.Hud.Visible = true;
        server.SetBlocks([.. places.Select(p => (p.At, BlockIds.Air))]);

        // Fischtrophäen an einer Wand: ihre Flossen aus der Nähe
        server.SetBlocks([.. from x in Enumerable.Range(-3, 7) from up in Enumerable.Range(0, 3) select (feet.Offset(x, up, -4), BlockIds.Granite)]);
        FishKind[] kinds = [FishKind.Perch, FishKind.Pike, FishKind.Carp];
        (BlockPos At, ushort, ItemStack[])[] mounts = [.. kinds.Select((k, i) => (feet.Offset(-2 + 2 * i, 1, -3), Selfcraft.Core.Content.TrophyIds.MountOf(2),
            new ItemStack[] { new(Selfcraft.Core.Content.TrophyIds.StuffedOf(k), 1) }))];
        await Lay(s, mounts);
        s.Hud.Visible = false;
        for (int i = 0; i < mounts.Length; i++)
        {
            var at = mounts[i].At.Center;
            await Closeup(s, () => (s.Renderer.ToLocal(at + new Vec3d(0.35, 0.15, 0.85)), s.Renderer.ToLocal(at + new Vec3d(0, 0, -0.4))), $"trophae_{i}", 50, 0.4);
        }
        s.Hud.Visible = true;

        // alle Falter im Fach: dunkle müssen sich vom dunklen Grund abheben
        server.ClearInventoryForTest("Probe");
        for (int i = 0; i < Selfcraft.Core.Entities.Butterflies.All.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(Selfcraft.Core.Entities.Butterflies.ItemOf(i), 1));
        await Seconds(0.5);
        s.SetInventoryOpen(true);
        await Seconds(1.0);
        Shot("falter_fach");
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
    }
}
