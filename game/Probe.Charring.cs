using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Meiler wie in Vintage Story: in einer Grube Feuerholz stapeln, obenauf eine Feuerstelle bauen und anzünden, abdecken, Rauch über dem
/// Deckel, danach die Holzkohle Lage für Lage mit der Schaufel abtragen; dazu alle acht Höhen und die Lexikonseite.
/// </summary>
public partial class Probe
{
    private async Task CharcoalPit(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        ItemStack S(ushort id, int count = 1) => new(id, count);
        var clear = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int x = -3; x <= 9; x++)
        for (int z = -3; z <= 8; z++)
        {
            for (int down = 1; down <= 4; down++) clear.Add((P(x, -down, z), down == 1 ? Soil.Grass(Soil.DefaultTier) : Soil.Dirt(Soil.DefaultTier)));
            for (int up = 0; up <= 6; up++) clear.Add((P(x, up, z), BlockIds.Air));
        }
        // Grube 2 × 2, zwei tief: unten Holz, oben Platz für die Feuerstelle
        foreach (var (x, z) in new[] { (3, 2), (4, 2), (3, 3), (4, 3) })
        foreach (int y in new[] { -1, -2 }) clear.Add((P(x, y, z), BlockIds.Air));
        server.SetBlocks([.. clear]);
        server.ClearInventoryForTest("Probe");
        await Until(() => At(P(4, -2, 3)) == BlockIds.Air, 4, "Grube ausgehoben");
        var piles = new[] { P(3, -2, 2), P(4, -2, 2), P(3, -2, 3), P(4, -2, 3) };
        server.SetBlocks([.. piles.Select(p => (p, BlockIds.FirewoodPile))]);
        await Until(() => At(piles[3]) == BlockIds.FirewoodPile, 4, "vier Stapel");
        foreach (var p in piles) server.PutInContainerForTest(p, 0, S(ItemIds.Firewood, FireRules.PileMax));
        var eye = new Vec3d(feet.X + 4, feet.Y, feet.Z + 4.4); // am Rand der Grube
        var aim = new Vec3d(feet.X + 3.9, feet.Y - 1.2, feet.Z + 2.7);
        LookFrom(s, eye, aim);
        await Seconds(1);
        Shot("meiler_01_holz");

        // ---------------- Feuerstelle obenauf bauen und anzünden, wie es ein Spieler tut ----------------
        BlockPos under = piles[0], fire = under.Offset(0, 1, 0);
        await HandTo(s, 0, S(ItemIds.DryGrass, 2));
        s.Client.UseBlock(under, sneak: true);
        await Until(() => At(fire) == BlockIds.FirepitBuild, 3, "Trockengras auf dem Stapel");
        await HandTo(s, 0, S(ItemIds.Firewood, FireRules.FirepitWood));
        for (int i = 0; i < FireRules.FirepitWood; i++) s.Client.UseBlock(fire);
        await Until(() => At(fire) == BlockIds.Campfire, 3, "Feuerstelle auf dem Stapel");
        await Seconds(0.8);
        Shot("meiler_02_feuerstelle");
        await HandTo(s, 0, S(BlockIds.Torch));
        s.Client.Ignite(fire, false);
        await Seconds(FireRules.IgniteSecondsFire + 0.4);
        s.Client.Ignite(fire, true);
        await Until(() => At(fire) == BlockIds.PitFire && piles.All(p => At(p) == BlockIds.CharcoalPitLit), 4, "Meiler brennt");
        await Seconds(2);
        Shot("meiler_03_brennt");

        // ---------------- Abdecken: die drei anderen Stapel und die Feuerstelle ----------------
        ushort dirt = Soil.Dirt(Soil.DefaultTier);
        server.SetBlocks([.. piles.Skip(1).Select(p => (p.Offset(0, 1, 0), dirt))]);
        await Until(() => At(piles[3].Offset(0, 1, 0)) == dirt, 3, "drei Stapel zu");
        await Seconds(0.8);
        Shot("meiler_04_halb_zu");
        server.SetBlocks((fire.Offset(0, 1, 0), dirt));
        await Until(() => At(fire.Offset(0, 1, 0)) == dirt, 3, "Deckel drauf");
        LookFrom(s, new Vec3d(feet.X + 4, feet.Y, feet.Z + 7.6), new Vec3d(feet.X + 4, feet.Y + 1.1, feet.Z + 2.8));
        foreach (var p in piles) server.SetProgressForTest(p, 0.3, timer: 0);
        await Seconds(5);
        if (!piles.All(p => At(p) == BlockIds.CharcoalPitLit)) Fail("abgedeckter Meiler glimmt nicht weiter");
        Shot("meiler_05_raucht");

        // ---------------- Fertig, aufdecken, abschaufeln ----------------
        foreach (var p in piles) server.SetProgressForTest(p, 0.99999, timer: 0);
        await Until(() => piles.All(p => Charring.IsCoal(At(p))) && At(fire) == BlockIds.Air, 5, "Holzkohle, das Feuer ist weg");
        Note("Lagen: " + string.Join(", ", piles.Select(p => Charring.LayersOf(At(p)))));
        server.SetBlocks([.. piles.Select(p => (p.Offset(0, 1, 0), BlockIds.Air)), (fire.Offset(0, 1, 0), BlockIds.Air)]);
        await HandTo(s, 0, S(ItemIds.FlintShovel));
        LookFrom(s, eye, aim);
        await Seconds(1);
        Shot("meiler_06_holzkohle");
        int before = Charring.LayersOf(At(under));
        for (int i = 1; i <= 3; i++)
        {
            int left = before - i;
            s.Client.RequestBreak(under);
            await Until(() => At(under) == Charring.Block(left), 3, $"{i}. Lage abgetragen");
        }
        await Seconds(0.7);
        Shot("meiler_07_abgeschaufelt");

        // ---------------- Alle acht Höhen ----------------
        server.SetBlocks([.. Enumerable.Range(1, Charring.Layers).Select(n => (P(n - 1, 0, -2), Charring.Block(n)))]);
        await Until(() => At(P(7, 0, -2)) == Charring.Block(8), 3, "acht Höhen");
        LookFrom(s, new Vec3d(feet.X + 3.5, feet.Y, feet.Z + 1.7), new Vec3d(feet.X + 3.5, feet.Y + 0.1, feet.Z - 1.4));
        await Seconds(1);
        Shot("meiler_08_hoehen");

        s.OpenLexicon("guide:brenngrube");
        await Seconds(0.9);
        Shot("meiler_10_lexikon");
        for (int page = 2; page <= 4 && s.LexiconScreen.ScrollForProbe(620); page++)
        {
            await Seconds(0.4);
            Shot($"meiler_10_lexikon_{page}");
        }
        s.CloseLexicon();
        MouseCapture.Capture();
        server.ClearInventoryForTest("Probe");
        server.SetBlocks([.. Enumerable.Range(0, Charring.Layers).Select(n => (P(n, 0, -2), BlockIds.Air))]);
        LookFrom(s, new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5), new Vec3d(feet.X + 0.5, feet.Y + 1.6, feet.Z - 5));
        await Seconds(0.3);
    }
}
