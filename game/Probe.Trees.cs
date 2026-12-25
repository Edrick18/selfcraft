using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Baumschau: jede Art auf einer ebenen Wiese hoch über dem Land, von vorn, einmal vom jungen zum gewöhnlichen Baum und einmal vom
/// gewöhnlichen zum Riesen, dazu zwei Bilder am Stammfuß eines Riesen, eben und am Hang.
/// </summary>
public partial class Probe
{
    private async Task TreeParade(GameSession s)
    {
        var server = s.Server!;
        var home = s.Player.WorldPosition;
        var feet = home.ToBlockPos();
        const int half = 52, front = 64, back = 14;
        var stage = new BlockPos(feet.X, 178, feet.Z);
        BlockPos P(int x, int y, int z) => stage.Offset(x, y, z);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);

        BlockPos? stand = null; // Ausguck des letzten Bilds; er verschwindet erst, wenn der Spieler auf dem nächsten steht
        async Task Look(double fx, double fy, double fz, double tx, double ty, double tz, string shot)
        {
            var last = stand;
            var under = P((int)System.Math.Floor(fx), (int)fy - 1, (int)System.Math.Floor(fz));
            stand = fy > 0 ? under : null;
            if (fy > 0) server.SetBlocks([(under, BlockIds.Granite)]);
            await Until(() => At(under) != BlockIds.Air, 5, "Block unter dem Ausguck");
            server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 90);
            var at = new Vec3d(stage.X + fx, stage.Y + fy + 0.02, stage.Z + fz);
            s.Client.SendChat(FormattableString.Invariant($"/tp {at.X} {at.Y} {at.Z}"));
            await Until(() => System.Math.Abs(s.Player.WorldPosition.X - at.X) < 1 && System.Math.Abs(s.Player.WorldPosition.Z - at.Z) < 1, 5, "beim Ausguck");
            double x = tx - fx, y = ty - (fy + 1.62), z = tz - fz;
            s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
            s.Player.Body.Pitch = System.Math.Atan2(y, System.Math.Sqrt(x * x + z * z));
            await Seconds(0.8);
            if (last is { } old && old != under) server.SetBlocks([(old, BlockIds.Air)]);
            await Seconds(1);
            Shot(shot);
        }

        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        s.SetInventoryOpen(false);
        var meadow = new List<(BlockPos, ushort)>();
        for (int x = -half; x <= half; x++)
        for (int z = -back; z <= front; z++)
        {
            meadow.Add((P(x, -1, z), Soil.Grass(2)));
            meadow.Add((P(x, -2, z), Soil.Dirt(2)));
        }
        server.SetBlocks([.. meadow]);
        s.Client.SendChat($"/tp {stage.X + 0.5} {stage.Y + 0.2} {stage.Z + 30.5}".Replace(',', '.'));
        await Until(() => meadow.All(m => At(m.Item1) == m.Item2), 20, "Wiese");

        var standing = new HashSet<BlockPos>();
        async Task Plant(IEnumerable<(TreePlan Plan, int X, Func<int, int, int>? Ground)> trees)
        {
            var set = standing.ToDictionary(p => p, _ => BlockIds.Air);
            standing.Clear();
            foreach (var (plan, x, ground) in trees)
            foreach (var b in Trees.Shape(plan, (ox, oy, oz) => Hashing.Unit((long)plan.Dice, ox, oy + 9, oz), ground))
            {
                var p = P(x + b.Dx, b.Dy, b.Dz);
                if (!Trees.IsLog(set.GetValueOrDefault(p))) set[p] = b.Id;
                standing.Add(p);
            }
            server.SetBlocks([.. set.Select(b => (b.Key, b.Value))]);
            await Until(() => set.All(b => At(b.Key) == b.Value), 12, "Bäume stehen");
            await Seconds(1);
        }

        TreePlan Plan(TreeKind kind, double size, int i) => new(kind, size, Hashing.Hash(2026, (int)kind, i, 5));
        double[] small = [0, 0, 0.25, 0.25, 0.5, 0.5, 0.5], big = [0.5, 0.75, 0.75, 1, 1, 1];
        foreach (var kind in Enum.GetValues<TreeKind>())
        {
            string name = $"baum_{(int)kind:00}_{kind}".ToLowerInvariant();
            await Plant(small.Select((size, i) => (Plan(kind, size, i), (i - 3) * 10, (Func<int, int, int>?)null)));
            await Look(0.5, 5, 34.5, 0, 7, 0, name + "_klein");
            int tall = Trees.TrunkHeight(new TreePlan(kind, 1, 1));
            await Plant(big.Select((size, i) => (Plan(kind, size, i + 10), (int)((i - 2.5) * 16), (Func<int, int, int>?)null)));
            await Look(0.5, 7, 48.5, 0, System.Math.Max(8, tall * 0.5), 0, name + "_gross");
        }

        // Stammfuß: eine Rieseneiche auf ebenem Boden, ein Kapok am Hang, der nach links abfällt und nach hinten ansteigt
        await Plant([(Plan(TreeKind.Oak, 1, 3), 0, null)]);
        await Look(5.5, 0, 6.5, 0, 1.6, 0, "stammfuss_eiche");
        int Slope(int x, int z) => (int)System.Math.Floor((x - z) / 3.0);
        var hill = new List<(BlockPos, ushort)>();
        for (int x = -9; x <= 9; x++)
        for (int z = -9; z <= 9; z++)
        for (int y = -7; y < Slope(x, z); y++) hill.Add((P(x, y, z), y == Slope(x, z) - 1 ? Soil.Grass(2) : Soil.Dirt(2)));
        for (int x = -9; x <= 9; x++)
        for (int z = -9; z <= 9; z++)
        for (int y = Slope(x, z); y < 0; y++) hill.Add((P(x, y, z), BlockIds.Air));
        await Plant([]);
        server.SetBlocks([.. hill]);
        await Until(() => hill.All(b => At(b.Item1) == b.Item2), 10, "Hang");
        await Plant([(Plan(TreeKind.Kapok, 1, 2), 0, Slope)]);
        await Look(6.5, 0, 6.5, 0, 1, 0, "stammfuss_kapok_hang");

        await Plant([]);
        s.Client.SendChat($"/tp {home.X} {home.Y + 0.2} {home.Z}".Replace(',', '.'));
        server.SetBlocks([.. meadow.Concat(hill).Select(m => (m.Item1, BlockIds.Air)).Distinct()]);
        await Seconds(2);
    }

    /// <summary>Eine freie Wiese um den Spieler, Blick nach −Z; <paramref name="also"/> kommt gleich mit hinein.</summary>
    private async Task Lawn(GameSession s, BlockPos feet, int height, IEnumerable<(BlockPos, ushort)> also)
    {
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        s.SetInventoryOpen(false);
        s.Server!.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
        s.Server.ClearInventoryForTest("Probe");
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -16; x <= 16; x++)
        for (int z = -24; z <= 6; z++)
        {
            for (int y = -4; y <= -2; y++) b[feet.Offset(x, y, z)] = Soil.Dirt(2);
            b[feet.Offset(x, -1, z)] = Soil.Grass(2);
            for (int y = 0; y <= height; y++) b[feet.Offset(x, y, z)] = BlockIds.Air;
        }
        foreach (var (p, id) in also) b[p] = id;
        s.Server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
        await Until(() => b.All(p => s.Client.World.GetBlock(p.Key) == p.Value), 15, "Wiese steht");
        await Seconds(1);
    }

    private static void LookFrom(GameSession s, BlockPos feet, double fx, double fy, double fz, double tx, double ty, double tz)
    {
        s.Player.Teleport(new Vec3d(feet.X + 0.5 + fx, feet.Y + fy, feet.Z + 0.5 + fz));
        double x = tx - fx, y = ty - (fy + 1.62), z = tz - fz;
        s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
        s.Player.Body.Pitch = System.Math.Atan2(y, System.Math.Sqrt(x * x + z * z));
    }

    /// <summary>Zwei Eichensetzlinge neben einer Hütte mit Beet und Truhe: vorher und nachdem sie gewachsen sind.</summary>
    private async Task Saplings(GameSession s)
    {
        var feet = s.Player.WorldPosition.ToBlockPos();
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        var hut = new Dictionary<BlockPos, ushort>();
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        for (int x = -3; x <= 3; x++)
        for (int z = -15; z <= -10; z++)
        {
            bool side = System.Math.Abs(x) == 3, front = z is -15 or -10, wall = side || front, corner = side && front;
            for (int y = 0; y < 4; y++)
            {
                bool door = x == 0 && z == -10 && y < 2, window = side && y == 2 && z is (-13 or -12);
                if (wall && !door && !window) hut[P(x, y, z)] = corner ? BlockIds.LogPlaced : BlockIds.Cob;
            }
        }
        for (int x = -4; x <= 4; x++)
        for (int z = -16; z <= -9; z++) hut[P(x, 4, z)] = BlockIds.Planks;
        for (int x = -10; x <= -7; x++)
        for (int z = -8; z <= -7; z++) (hut[P(x, -1, z)], hut[P(x, 0, z)]) = (Soil.Farmland(2), Farming.Wheat.RipeStage);
        hut[P(2, 0, -8)] = BlockIds.Chest;
        BlockPos left = P(-6, 0, -10), right = P(6, 0, -11);
        await Lawn(s, feet, 26, hut.Select(b => (b.Key, b.Value)).Append((left, BlockIds.Sapling)).Append((right, BlockIds.Sapling)));
        LookFrom(s, feet, 0, 0, 4.5, 0, 3.8, -10);
        await Seconds(1.2);
        Shot("setzling_1_vorher");

        s.Server!.SetBlockTimerForTest(left, 0);
        s.Server.SetBlockTimerForTest(right, 0);
        await Until(() => At(left) == BlockIds.Log && At(right) == BlockIds.Log, 8, "Setzlinge gewachsen");
        await Seconds(1.5);
        Shot("setzling_2_gewachsen");
        var (one, two) = (Trees.Find(s.Client.World, left), Trees.Find(s.Client.World, right));
        Note($"Bäume aus Setzlingen: {one.Count} und {two.Count} Blöcke, {one.Max(p => p.Y) - left.Y + 1} und {two.Max(p => p.Y) - right.Y + 1} hoch");
        if (one.Count < 15 || two.Count < 15) Fail("Ein Setzling wurde kein ganzer Baum");
        if (hut.Any(b => At(b.Key) != b.Value)) Fail("Ein Baum hat an der Hütte etwas verändert");
        LookFrom(s, feet, 12, 0, -2, 4, 4, -11);
        await Seconds(1.2);
        Shot("setzling_3_an_der_wand");
        LookFrom(s, feet, 0, 0, 0, 0, 1.6, -5);
    }

    /// <summary>Eine Rieseneiche von Hand gefällt, mit gehaltener Maustaste und Eisenbeil wie im Spiel: vorher, beim Schlagen, im Fallen, nachher.</summary>
    private async Task GiantByHand(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        var plan = new TreePlan(TreeKind.Oak, 1, Hashing.Hash(2026, (int)TreeKind.Oak, 3, 5)); // der Riese aus dem Bild „stammfuss_eiche“
        var root = feet.Offset(0, 0, -11);
        var tree = Trees.Shape(plan, (x, y, z) => Hashing.Unit((long)plan.Dice, x, y + 9, z)).Select(b => (Pos: root.Offset(b.Dx, b.Dy, b.Dz), b.Id)).ToList();
        await Lawn(s, feet, 30, tree);
        server.SetSlotForTest("Probe", 0, new ItemStack(Metals.Tool(Metal.Iron, MetalTool.Axe), 1));
        await Until(() => !s.Client.Inventory[0].IsEmpty, 3, "Beil");
        s.Client.SelectSlot(0);
        LookFrom(s, feet, 0, 0, 5.5, 0.5, 7, -10.5);
        await Seconds(1.5);
        Shot("riese_1_steht");

        // Hingehen, wo keine Wurzel im Weg liegt, und auf den dritten Block des Stamms zielen, knapp über den Wurzeln
        var cut = root.Offset(0, 2, 0);
        var roots = Trees.RootColumns(plan).ToHashSet();
        bool aimed = false;
        foreach (var (dx, dz) in new[] { (0.5, 4.2), (4.2, 0.5), (-3.2, 0.5), (0.5, -3.2), (3.4, 3.4), (-2.4, 3.4) })
        {
            if (roots.Contains(((int)System.Math.Floor(dx), (int)System.Math.Floor(dz)))) continue;
            LookFrom(s, feet, dx - 0.5, 0, -11 + dz - 0.5, 0.5, 2.5, -10.5);
            await Seconds(0.6);
            if (s.Player.Target is { } hit && hit.Block.Y == cut.Y && Trees.IsLog(At(hit.Block)) && hit.Block.X - root.X is 0 or 1 && hit.Block.Z - root.Z is 0 or 1) { cut = hit.Block; aimed = true; break; }
        }
        if (!aimed) { Fail($"Kein freier Blick auf den Stamm ({s.Player.Target?.Block})"); return; }
        var falls = Trees.Find(s.Client.World, cut).ToHashSet();
        var stays = tree.Select(b => b.Pos).Where(p => !falls.Contains(p)).ToList();
        int logs = falls.Count(p => Trees.IsLog(At(p)));
        double wait = Trees.Resistance(s.Client.World, [.. falls]);
        Note($"Rieseneiche: {tree.Count} Blöcke, {falls.Count} fallen, davon {logs} Stämme; {wait:0.0} × so lange wie ein Stamm");
        var watch = System.Diagnostics.Stopwatch.StartNew();
        LeftButton(true);
        await Until(() => s.Player.BreakProgress > 0.5, 20, "halb durch");
        Shot("riese_2_beim_schlagen");
        await Until(() => At(cut) == BlockIds.Air, 20, "durch");
        LeftButton(false);
        Note($"Von Hand gefällt nach {watch.Elapsed.TotalSeconds:0.0} s");
        LookFrom(s, feet, 0, 0, 5.5, 0.5, 7, -10.5);
        await Seconds(0.3);
        Shot("riese_3_faellt");
        await Until(() => falls.All(p => At(p) == BlockIds.Air), 6, "alles gefallen");
        Note($"Alles weg nach {watch.Elapsed.TotalSeconds:0.0} s");
        await Seconds(1);
        LookFrom(s, feet, 0, 0, -3, 0.5, 1, -10.5);
        await Seconds(1);
        Shot("riese_4_stumpf");
        if (stays.Any(p => At(p) == BlockIds.Air)) Fail("Vom Stumpf und seinen Wurzeln fehlt etwas");
        if (tree.Any(b => b.Pos.Y > cut.Y && At(b.Pos) != BlockIds.Air)) Fail("Über dem Schnitt hängt noch etwas");
        int wood = server.LooseItemCount(BlockIds.Log) + s.Client.Inventory.CountOf(BlockIds.Log);
        if (wood != logs) Fail($"{logs} Stämme gefällt, {wood} Holz");
        server.ClearInventoryForTest("Probe");
        LookFrom(s, feet, 0, 0, 0, 0, 1.6, -5);
    }
}
