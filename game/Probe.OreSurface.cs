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
/// Lose Erzbrocken, wie man sie findet: alle Sorten nebeneinander auf Gras, Sand und Erde, Kupfer und Zinn von nah, ihre Symbole in der
/// Schnellleiste, Funde im hohen Gras auf zwölf Blöcke und die nächsten Kupferfundstellen der Probewelt mit gezählten Brocken.
/// Nur auf Wunsch (<c>--only=OreSurface</c>); die Stellen sind fest, so lassen sich zwei Stände vergleichen.
/// </summary>
public partial class Probe
{
    private async Task OreSurface(GameSession s)
    {
        var server = s.Server!;
        var gen = server.Generator;
        var home = s.Player.WorldPosition;
        var feet = await BuildingSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);

        ushort[] ores =
        [
            BlockIds.LooseCopper, Minerals.LooseMalachite, BlockIds.LooseTin, BlockIds.LooseIron, Minerals.LooseLimonite, Minerals.LooseMagnetite,
            Minerals.LooseLignite, Minerals.LooseZinc, Minerals.LooseBismuth, Minerals.LoosePyrite, Minerals.LooseCerussite,
        ];
        var b = new List<(BlockPos, ushort)>();
        // Drei Streifen: Gras, Sand, Erde; links die elf Erze, rechts Feuerstein und Steine zum Größenvergleich
        foreach (var (z, ground) in new[] { (-4, Soil.Grass(2)), (-6, BlockIds.Sand), (-8, Soil.Dirt(2)) })
        {
            for (int x = -7; x <= 9; x++) { b.Add((P(x, -1, z), ground)); b.Add((P(x, -1, z + 1), ground)); }
            for (int i = 0; i < ores.Length; i++) b.Add((P(-6 + i, 0, z), ores[i]));
            b.Add((P(6, 0, z), BlockIds.LooseFlint));
            b.Add((P(7, 0, z), BlockIds.LooseStones));
        }
        server.SetBlocks([.. b]);
        await Seconds(1.5);
        await HighShot(s, "erze_boden", V(0, 4.5, 0.5), V(0, 0, -6), 1.2);
        await HighShot(s, "erze_nah_links", V(-4.5, 1.2, -1.8), V(-4.5, 0, -5.6));
        await HighShot(s, "erze_nah_mitte", V(-1, 1.2, -1.8), V(-1, 0, -5.6));
        await HighShot(s, "erze_nah_rechts", V(3, 1.2, -1.8), V(3, 0, -5.6));

        // Symbole in der Schnellleiste
        ushort[] items =
        [
            ItemIds.CopperNugget, ItemIds.MalachiteChunk, ItemIds.Cassiterite, ItemIds.IronOreChunk, ItemIds.LimoniteChunk, ItemIds.MagnetiteChunk,
            ItemIds.Sphalerite, ItemIds.Bismuthinite, ItemIds.Galena,
        ];
        for (int i = 0; i < items.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(items[i], 1));
        await Until(() => s.Client.Inventory[items.Length - 1].Id == items[^1], 4, "Erze in der Schnellleiste");
        await BuildingShot(s, "erze_symbole", V(0, 0, 0.5), V(0, 0, -4), 0.8);
        server.ClearInventoryForTest("Probe");

        // Hohes Gras: acht Kupferbrocken und zwei Zinnsteine in zehn bis vierzehn Blöcken Entfernung, dazu gewöhnliche Funde
        b.Clear();
        for (int x = -12; x <= 12; x++)
        for (int z = -16; z <= -1; z++)
        {
            b.Add((P(x, -1, z), Soil.Grass(2)));
            b.Add((P(x, 0, z), Math.Abs(x * 7 + z * 13 + x * z) % 9 < 5 ? BlockIds.TallGrass : BlockIds.Air));
        }
        foreach (var (x, z) in new[] { (-3, -11), (-1, -12), (0, -10), (1, -13), (2, -11), (3, -14), (-2, -14), (1, -10) }) b.Add((P(x, 0, z), BlockIds.LooseCopper));
        foreach (var (x, z) in new[] { (-6, -12), (6, -11) }) b.Add((P(x, 0, z), BlockIds.LooseTin));
        foreach (var (x, z) in new[] { (-5, -10), (4, -12), (-4, -14), (5, -13) }) b.Add((P(x, 0, z), BlockIds.LooseStones));
        foreach (var (x, z) in new[] { (-2, -10), (3, -10) }) b.Add((P(x, 0, z), BlockIds.LooseFlint));
        server.SetBlocks([.. b]);
        await Seconds(1.5);
        await BuildingShot(s, "erze_gras_12", V(0, 0, 0), V(0, 0, -12), 1.2);
        await HighShot(s, "erze_gras_12_hoch", V(0, 3, -1), V(0, 0, -12), 1);

        // Die nächsten flachen Kupferfundstellen der Probewelt: so viele Brocken liegen dort wirklich
        var at = home.ToBlockPos();
        // Je die drei nächsten bisherigen und zusätzlichen Nester
        List<Deposit> Near(IEnumerable<Deposit> from) => from
            .Where(d => d is { Kind: DepositKind.Copper, Nest: true } && gen.SurfaceHeight(d.X, d.Z) > WorldConstants.SeaLevel
                && gen.SurfaceHeight(d.X, d.Z) - d.Y <= TerrainGenerator.HintDepth)
            .OrderBy(d => Math.Pow(d.X - at.X, 2) + Math.Pow(d.Z - at.Z, 2)).Take(3).ToList();
        var fresh = Near(gen.ExtraOresIn(at.X - 1500, at.Z - 1500, at.X + 1500, at.Z + 1500));
        var nests = Near(gen.DepositsNear(at.X, at.Z, 900)).Concat(fresh).ToList();
        if (nests.Count == 0) { Fail("Keine flache Kupferfundstelle in der Nähe"); return; }
        int all = 0, n = 0;
        foreach (var d in nests)
        {
            var spot = new Vec3d(d.X + 0.5, gen.SurfaceHeight(d.X, d.Z) + 1, d.Z + 0.5);
            await ReachPlace(s, spot);
            await AllBuilt(s, "Kupferfundstelle");
            int found = 0, reachX = (int)Math.Ceiling((double)d.HalfX), reachZ = (int)Math.Ceiling((double)d.HalfZ);
            for (int dx = -reachX; dx <= reachX; dx++)
            for (int dz = -reachZ; dz <= reachZ; dz++)
            {
                var p = new BlockPos(d.X + dx, gen.SurfaceHeight(d.X + dx, d.Z + dz) + 1, d.Z + dz);
                if (s.Client.World.GetBlock(p) == d.Hint) found++;
            }
            all += found;
            n++;
            Note($"Kupferfundstelle {n}{(fresh.Contains(d) ? " (zusätzlich)" : "")}: {d.X - at.X:+0;-0}, {d.Z - at.Z:+0;-0} vom Start, {gen.SurfaceHeight(d.X, d.Z) - d.Y} Blöcke tief, {found} lose Brocken");
            s.Client.SendChat("/zeit 11");
            await HighShot(s, $"erze_fundstelle_{n}", spot + new Vec3d(0, 6, 9), spot, 1.2);
        }
        Note($"Kupferfundstellen zusammen: {all} lose Brocken an {n} Stellen");
        await ReachPlace(s, home);
    }
}
