using System;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Vintage-Treue 8, Teil 3 im Probelauf: vor dem Spieler ein Acker mit Reis, Maniok, Ananas, Kürbis, Fenchel und Süßholz in allen
/// ihren Stufen (je eine Reihe), daneben ein Kürbisbeet aus vier Mutterpflanzen: erst treiben sie Ranken, die blühen und Kürbisse
/// ansetzen, dann reifen die Kürbisse und die Ranken verwelken.
/// </summary>
public partial class Probe
{
    private async Task NewCrops(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);

        var stage = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int a = 2; a <= 34; a++)
        for (int sd = -16; sd <= 20; sd++)
        {
            stage.Add((At(a, sd, -1), Soil.Grass(2)));
            for (int up = 0; up <= 8; up++) stage.Add((At(a, sd, up), BlockIds.Air));
        }
        var crops = new[] { Farming.Rice, Farming.Cassava, Farming.Pineapple, Farming.Pumpkin, Farming.Fennel, Farming.Licorice };
        int RowSide(int c) => -13 + c * 3;
        for (int c = 0; c < crops.Length; c++)
        for (int st = 0; st < crops[c].Stages; st++)
        {
            var p = At(6 + st, RowSide(c));
            stage.Add((p.Offset(0, -1, 0), Soil.Farmland(2)));
            stage.Add((p, (ushort)(crops[c].FirstStage + st)));
        }
        // Kürbisbeet: vier Mutterpflanzen in Stufe 3, das Wasser zwei Blöcke dahinter
        var mothers = new[] { At(12, 10), At(12, 16), At(22, 10), At(22, 16) };
        foreach (var m in mothers)
        {
            stage.Add((m.Offset(0, -1, 0), Soil.Farmland(2)));
            stage.Add((m.Offset(-2, -1, 0), BlockIds.Water));
            stage.Add((m, (ushort)(Farming.Pumpkin.FirstStage + 2)));
        }
        server.SetBlocks([.. stage]);
        var lastPine = At(6 + 15, RowSide(2));
        await Until(() => s.Client.World.GetBlock(lastPine) == Farming.Pineapple.RipeStage && mothers.All(m => s.Client.World.GetBlock(m) == Farming.Pumpkin.FirstStage + 2),
            3, "Acker und Kürbisbeet");
        server.RemoveCreaturesNearForTest(At(18, 2).Center, 40);
        Note("Reihen: " + string.Join(", ", crops.Select(c => $"{c.Name} {c.Stages} Stufen")));

        foreach (var m in mothers)
        {
            server.SetSoilNutrients(m.Offset(0, -1, 0), new SoilNutrients(100, 100, 100));
            server.AdvanceFarmlandForTest(m.Offset(0, -1, 0), 40 * 24, temperature: 20);
        }
        int VinesNear() => mothers.Sum(m => Enumerable.Range(-4, 9).Sum(dz => Enumerable.Range(-4, 9).Count(dx => Pumpkins.IsVine(s.Client.World.GetBlock(m.Offset(dx, 0, dz))))));
        int FruitsNear(bool ripe) => mothers.Sum(m => Enumerable.Range(-5, 11).Sum(dz => Enumerable.Range(-5, 11).Count(dx =>
            s.Client.World.GetBlock(m.Offset(dx, 0, dz)) is var id && (ripe ? id == Pumpkins.FruitRipe : Pumpkins.IsFruit(id)))));
        await Until(() => VinesNear() >= 8, 5, "Ranken an den Kürbispflanzen");
        Note($"Kürbisbeet: {VinesNear()} junge Ranken, die Pflanzen stehen in Stufe {s.Client.World.GetBlock(mothers[0]) - Farming.Pumpkin.FirstStage + 1}");

        // Eine Säule trägt die Kamera
        async Task Pillar(BlockPos foot, int height, ushort id)
        {
            server.SetBlocks([.. Enumerable.Range(0, height).Select(i => (foot.Offset(0, i, 0), id))]);
            await Until(() => s.Client.World.GetBlock(foot.Offset(0, height - 1, 0)) == id, 3, "Kamerasäule");
        }
        async Task From(BlockPos foot, int height, BlockPos target, string shot)
        {
            await Pillar(foot, height, BlockIds.Stone);
            s.Player.Body.Position = new Vec3d(foot.X + 0.5, foot.Y + height, foot.Z + 0.5);
            await AimAt(s, target, 8, 16, 8);
            await Seconds(0.8);
            Shot(shot);
            await Pillar(foot, height, BlockIds.Air);
        }

        await From(At(3, -6), 4, At(12, -6, -1), "203_feldfruechte_reihen");
        await From(At(13, -11), 2, At(13, -7, -1), "204_reis_maniok_ananas");
        await From(At(13, 6), 2, At(13, 1, -1), "205_kuerbis_fenchel_suessholz");

        // Ranken wachsen aus und blühen; Kürbisse setzen an
        server.AdvancePumpkinsForTest(42);
        int Blooming() => mothers.Sum(m => Enumerable.Range(-4, 9).Sum(dz => Enumerable.Range(-4, 9).Count(dx => s.Client.World.GetBlock(m.Offset(dx, 0, dz)) == Pumpkins.VineBlooming)));
        await Until(() => FruitsNear(false) > 0 || Blooming() > 0, 5, "Blüten oder junge Kürbisse");
        await Seconds(0.5);
        Note($"nach 42 Stunden: {VinesNear()} Ranken, {Blooming()} blühend, {FruitsNear(false)} junge Kürbisse");
        await From(At(8, 13), 4, At(17, 13, -1), "206_kuerbisranken_bluete");

        server.AdvancePumpkinsForTest(240);
        await Until(() => FruitsNear(true) > 0 && FruitsNear(true) == FruitsNear(false), 5, "reife Kürbisse");
        foreach (var m in mothers) server.AdvanceFarmlandForTest(m.Offset(0, -1, 0), 20 * 24, temperature: 20);
        await Until(() => mothers.All(m => s.Client.World.GetBlock(m) == Farming.Pumpkin.RipeStage), 5, "Kürbispflanzen ausgewachsen");
        Note($"nach 12 Tagen: {FruitsNear(true)} reife Kürbisse, Ranken verwelkt");
        await From(At(8, 13), 4, At(17, 13, -1), "207_kuerbisse_reif");

        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }
}
