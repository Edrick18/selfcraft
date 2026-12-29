using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Die Holzsorten-Möbel: jede Familie in allen zwölf Hölzern nebeneinander, dazu im Fach und in der Hand.</summary>
public partial class Probe
{
    private async Task WoodLook(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.ClearInventoryForTest("Probe");
        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z - 13.5);
        s.Player.Body.Yaw = System.Math.PI;
        s.Player.Body.Pitch = -0.1;
        await Seconds(0.5);
        s.Hud.Visible = false;

        // Zwei Reihen zu sechs: hinten auf Sockeln Eiche bis Walnuss, vorn Akazie bis Purpurherz; Eiche steht links
        BlockPos At(int w, int height) => feet.Offset(5 - 2 * (w % 6), w < 6 ? height : 0, w < 6 ? 2 : 0);

        async Task Stage(string name, int height, float camHeight, Func<int, BlockPos, IEnumerable<(BlockPos, ushort)>> build, Func<Task>? after = null)
        {
            server.SetBlocks([.. from x in Enumerable.Range(-9, 19) from z in Enumerable.Range(-4, 10) from up in Enumerable.Range(-1, 7)
                select (feet.Offset(x, up, z), up < 0 ? BlockIds.Granite : BlockIds.Air)]);
            var blocks = new List<(BlockPos, ushort)>();
            for (int w = 0; w < WoodVariants.Woods; w++)
            {
                var at = At(w, height);
                for (int up = 0; w < 6 && up < height; up++) blocks.Add((at.Offset(0, up - height, 0), BlockIds.Granite));
                blocks.AddRange(build(w, at));
            }
            server.SetBlocks([.. blocks]);
            await Until(() => blocks.All(b => s.Client.World.GetBlock(b.Item1) == b.Item2), 8, $"{name} steht");
            if (after is not null) await after();
            await Seconds(1.0);
            var mid = feet.Center;
            await Closeup(s, () => (s.Renderer.ToLocal(mid + new Vec3d(0, camHeight, -9)), s.Renderer.ToLocal(mid + new Vec3d(0, height * 0.6, 1))), name, 44, 0.6);
        }

        static IEnumerable<(BlockPos, ushort)> Walled(BlockPos at, ushort block) => [(at, block), (at.Offset(0, 0, 1), BlockIds.Granite)];

        await Stage("1_tueren", 2, 3.6f, (w, at) =>
        {
            ushort door = WoodVariants.In(BlockIds.WoodDoor, w);
            return [(at, Doors.Make(door, 0, false, false)), (at.Offset(0, 1, 0), Doors.Make(door, 0, false, true))];
        });
        await Stage("2_falltueren", 1, 4.6f, (w, at) => [(at, WoodVariants.In(BlockIds.WoodHatch, w))]);
        await Stage("3_leitern", 2, 3.6f, (w, at) =>
        {
            ushort ladder = (ushort)(WoodVariants.In(Ladders.ItemOf(LadderKind.Wood), w) + 0);
            return [.. Walled(at, ladder), .. Walled(at.Offset(0, 1, 0), ladder)];
        });
        await Stage("4_kisten", 1, 3.4f, (w, at) => [(at, WoodVariants.In(Stowage.Crate, w))]);
        await Stage("5_kisten_offen", 1, 4.2f, (w, at) => [(at, WoodVariants.In(Stowage.CrateOpen, w))]);
        await Stage("6_schraenke", 1, 3.0f, (w, at) => [(at, WoodVariants.In((ushort)(Shelves.Cupboard + 2), w))]);
        await Stage("7_buecherregale", 1, 3.0f, (w, at) => [(at, WoodVariants.In((ushort)(DecoShelf.BookShelf(3) + 2), w))]);
        await Stage("8_rollenregale", 1, 3.0f, (w, at) => [(at, WoodVariants.In((ushort)(DecoShelf.ScrollRack0 + 2), w))]);
        await Stage("9_halterungen", 1, 2.6f, (w, at) => Walled(at, WoodVariants.In((ushort)(TrophyIds.MountOf(2) + 2), w)));
        foreach (var (kind, name) in new[] { (0, "10_figur_baer"), (4, "11_figur_wolf") })
        {
            ushort figure = WoodVariants.In((ushort)(TrophyIds.Figurehead + kind), 0);
            await Stage(name, 1, 3.2f, (w, at) => [(at, WoodVariants.In(figure, w))], async () =>
            {
                for (int w = 0; w < WoodVariants.Woods; w++) server.FigureheadForTest(At(w, 1), 2);
                await Until(() => Enumerable.Range(0, WoodVariants.Woods).All(w => s.DisplayView.PartsAt(At(w, 1)) > 0), 8, "die Figuren stehen auf den Sockeln");
            });
        }
        s.Hud.Visible = true;

        // Im Fach: je Zeile eine Familie, Eiche zuerst
        ushort[] families =
        [
            BlockIds.WoodDoor, BlockIds.WoodHatch, Ladders.ItemOf(LadderKind.Wood), Stowage.Crate, Shelves.Cupboard, DecoShelf.BookShelf0,
            DecoShelf.ScrollRack0, TrophyIds.MountOf(0), TrophyIds.MountOf(1), TrophyIds.MountOf(2), TrophyIds.Figurehead, (ushort)(TrophyIds.Figurehead + 2),
        ];
        for (int page = 0; page * 3 < families.Length; page++)
        {
            server.ClearInventoryForTest("Probe");
            var shown = families.Skip(page * 3).Take(3).SelectMany(f => Enumerable.Range(0, WoodVariants.Woods).Select(w => WoodVariants.In(f, w))).ToArray();
            static int Slot(int i) => i < Inventory.HotbarSize ? i : i + Inventory.BagSlots; // hinter der Schnellleiste liegen die Plätze der Taschen selbst
            for (int i = 0; i < shown.Length; i++) server.SetSlotForTest("Probe", Slot(i), new ItemStack(shown[i], 1));
            await Until(() => s.Client.Inventory[Slot(shown.Length - 1)].Id == shown[^1], 5, "alle Sorten im Fach");
            s.SetInventoryOpen(true);
            await Seconds(1.2);
            Shot($"fach_{page}");
            s.SetInventoryOpen(false);
            await Seconds(0.3);
        }

        // In der Hand: je Familie ein anderes Holz vor freiem Himmel
        server.SetBlocks([.. from x in Enumerable.Range(-9, 19) from z in Enumerable.Range(-4, 10) from up in Enumerable.Range(0, 6) select (feet.Offset(x, up, z), BlockIds.Air)]);
        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = -0.15;
        (ushort Oak, int Wood)[] held =
        [
            (BlockIds.WoodDoor, 1), (BlockIds.WoodHatch, 5), (Ladders.ItemOf(LadderKind.Wood), 8), (Stowage.Crate, 10), (Shelves.Cupboard, 11),
            (DecoShelf.BookShelf0, 6), (TrophyIds.MountOf(2), 3), (TrophyIds.Figurehead, 7),
        ];
        int n = 0;
        foreach (var (oak, wood) in held)
        {
            ushort item = WoodVariants.In(oak, wood);
            server.ClearInventoryForTest("Probe");
            server.SetSlotForTest("Probe", 0, new ItemStack(item, 1));
            await Until(() => s.Client.Inventory[0].Id == item, 3, "im Fach");
            s.Client.SelectSlot(0);
            await Seconds(0.9);
            Shot($"hand_{n++}");
        }
        server.ClearInventoryForTest("Probe");
    }
}
