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

/// <summary><c>OldWoodLook</c>: alles aus alten und uralten Brettern neben demselben Stück aus Eiche, dazu im Rucksack und in der Hand.</summary>
public partial class Probe
{
    private async Task OldWoodLook(GameSession s)
    {
        var (cx, g, cz) = await ClutterGround(s, 48, 14);
        s.Hud.Visible = false;
        var b = new Dictionary<BlockPos, ushort>();
        BlockPos P(int x, int y, int z) => new(cx + x, g + 1 + y, cz + z);
        Vector3 L(double x, double y, double z) => s.Renderer.ToLocal(new Vec3d(cx + 0.5 + x, g + 1 + y, cz + 0.5 + z));
        int[] woods = [0, WoodVariants.Aged, WoodVariants.VeryAged];

        async Task Stage(string name, float back, float height, Action<int, int> build)
        {
            for (int k = 0; k < woods.Length; k++) build(woods[k], k * 5 - 5);
            await ClutterSet(s, [.. b.Select(p => (p.Key, p.Value))], name);
            await Closeup(s, () => (L(0, height, back), L(0, height * 0.42, 0)), name, 58, 0.6);
            await ClutterSet(s, [.. b.Select(p => (p.Key, BlockIds.Air))], "abräumen");
            b.Clear();
        }

        // Tür, Leiter an der Wand, Falltür davor; links Eiche, in der Mitte alt, rechts uralt
        await Stage("alt_tuer_leiter", 5.6f, 2.8f, (w, x) =>
        {
            ushort planks = Boards.BlockOf(Boards.Of(w)), door = WoodVariants.In(BlockIds.WoodDoor, w);
            for (int dx = -2; dx <= 2; dx++)
                for (int y = 0; y < 3; y++) b[P(x + dx, y, -1)] = planks;
            b[P(x - 1, 0, -1)] = Doors.Make(door, 0, false, false);
            b[P(x - 1, 1, -1)] = Doors.Make(door, 0, false, true);
            for (int y = 0; y < 3; y++) b[P(x + 1, y, 0)] = WoodVariants.In(Ladders.Make(LadderKind.Wood, 0), w);
            b[P(x, 0, 1)] = WoodVariants.In(BlockIds.WoodHatch, w);
        });
        await Stage("alt_moebel", 5.2f, 2.6f, (w, x) =>
        {
            b[P(x - 2, 0, 0)] = WoodVariants.In((ushort)(Shelves.Cupboard + 2), w);
            b[P(x - 1, 0, 0)] = WoodVariants.In((ushort)(DecoShelf.BookShelf(1) + 2), w);
            b[P(x, 0, 0)] = WoodVariants.In((ushort)(DecoShelf.ScrollRack0 + 2), w);
            b[P(x + 1, 0, 0)] = WoodVariants.In(Stowage.Crate, w);
            for (int dx = -2; dx <= 1; dx++) b[P(x + dx, 1, -1)] = BlockIds.Granite;
            b[P(x - 1, 1, 0)] = WoodVariants.In((ushort)(TrophyIds.MountOf(2) + 2), w);
        });
        await Stage("alt_weg_zaun", 5.4f, 3.4f, (w, x) =>
        {
            int age = Math.Max(0, w - WoodVariants.Aged);
            for (int dx = -2; dx <= 2; dx++)
            {
                b[P(x + dx, 0, 0)] = Paths.Wood(w == 0 ? 0 : WoodVariants.Aged, w == WoodVariants.VeryAged);
                b[P(x + dx, 0, 1)] = Paths.Wood(w == 0 ? 0 : WoodVariants.Aged, w == WoodVariants.VeryAged);
                b[P(x + dx, 0, -1)] = w == 0 ? BlockIds.BoardFence : MoreWoods.Fence(age);
            }
        });

        // Dach: links Eiche, rechts alte Bretter, darunter Wände aus denselben
        for (int side = 0; side < 2; side++)
        {
            int w = side == 0 ? 0 : WoodVariants.Aged, x0 = side == 0 ? -7 : 1;
            var kind = Roofs.Wooden(w);
            for (int x = x0; x < x0 + 6; x++)
            {
                for (int y = 0; y < 2; y++) foreach (int z in (int[])[-2, 2]) b[P(x, y, z)] = Boards.BlockOf(Boards.Of(w));
                for (int k = 0; k < 3; k++) (b[P(x, 2 + k, -3 + k)], b[P(x, 2 + k, 3 - k)]) = (Roofs.Slope(kind, 2), Roofs.Slope(kind, 0));
                b[P(x, 5, 0)] = Roofs.Ridge(kind, 0);
            }
        }
        await ClutterSet(s, [.. b.Select(p => (p.Key, p.Value))], "Dächer");
        await Closeup(s, () => (L(0, 7.5, 10), L(0, 2.6, 0)), "alt_dach", 62, 0.8);
        await Closeup(s, () => (L(4, 5.2, 6.4), L(4, 3.2, 1)), "alt_dach_nah", 54, 0.4);
        await Closeup(s, () => (L(9, 2, 5), L(4, 3, 0)), "alt_dach_giebel", 58, 0.4);
        s.Hud.Visible = true;

        ushort[] oaks = [BlockIds.WoodDoor, BlockIds.WoodHatch, Ladders.ItemOf(LadderKind.Wood), Shelves.Cupboard, DecoShelf.BookShelf0, DecoShelf.ScrollRack0, TrophyIds.MountOf(1), Stowage.Crate];
        await WareBag(s, [.. woods.Select(w => new ItemStack(Boards.Of(w), 1)), new(Paths.Wood(0), 1), new(Paths.Aged, 1), new(Roofs.Slope(RoofKind.WoodOak), 1), new(Roofs.Slope(RoofKind.WoodAged), 1),
            new(Roofs.Ridge(RoofKind.WoodAged), 1), .. oaks.SelectMany(o => WoodVariants.Kin(o).Where(i => WoodVariants.Of(i) is 0 or >= WoodVariants.Aged)).Select(i => new ItemStack(i, 1))], "alt_rucksack");
        await WareHand(s, new ItemStack(WoodVariants.In(BlockIds.WoodDoor, WoodVariants.Aged), 1), "alt_hand_tuer");
        await WareHand(s, new ItemStack(ItemIds.OldBoard0, 1), "alt_hand_brett");
    }
}
