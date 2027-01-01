using System;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Vintage-Treue 7, Teil 3 im Probelauf: links vom Spieler eine Wiese. Darauf ein Pferch aus Flechtzaun mit Trog und einer
/// Wildschweinrotte; eine Bache frisst sich satt, wird trächtig und wirft Frischlinge. Davor weidet eine Schafherde.
/// </summary>
public partial class Probe
{
    private async Task HerdsAndOffspring(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);

        var stage = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int a = -26; a <= -3; a++)
        for (int sd = -38; sd <= -12; sd++)
        {
            stage.Add((At(a, sd, -1), Soil.Grass(2)));
            for (int up = 0; up <= 6; up++) stage.Add((At(a, sd, up), BlockIds.Air));
        }
        for (int a = -24; a <= -14; a++)
        for (int sd = -36; sd <= -26; sd++)
            if (a is -24 or -14 || sd is -36 or -26) stage.Add((At(a, sd), BlockIds.WattleFence));
        var trough = At(-19, -35);
        stage.Add((trough, BlockIds.Trough));
        server.SetBlocks([.. stage]);
        await Until(() => s.Client.World.GetBlock(trough) == BlockIds.Trough, 3, "Wiese und Pferch");
        server.PutInContainerForTest(trough, 0, new ItemStack(ItemIds.Carrot, 16)); // ganz voll: Acht Möhren sind vier Portionen, und eine Rotte hat bis zu sechs Mäuler

        var penCenter = At(-19, -31).Center;
        var pigs = server.SpawnHerdForTest(EntityKind.Pig, penCenter);
        var sheep = server.SpawnHerdForTest(EntityKind.Sheep, At(-8, -33).Center);
        string Herd(int[] ids) => string.Join(", ", ids.Select(id => server.AnimalForTest(id)).Where(x => x is not null)
            .GroupBy(x => Livestock.Name(x!.Value.Kind, x.Value.Variant)).Select(g => $"{g.Count()} {g.Key}"));
        Note($"Rotte: {Herd(pigs)} (Herde {server.AnimalForTest(pigs[0])?.Herd}); Schafherde: {Herd(sheep)} (Herde {server.AnimalForTest(sheep[0])?.Herd})");

        // Eine Bache frisst die zehnte Portion aus dem Trog und wird trächtig; dann werfen lassen
        int sow = pigs.First(id => server.AnimalForTest(id) is { Variant: Livestock.Female });
        server.SetLivestockForTest(sow, portions: 9);
        server.SetFodderForTest(sow, nutrition: 0.6); // wilde Tiere kommen auch mager zur Welt, und magere werden nicht trächtig
        await Until(() => server.AnimalForTest(sow) is { PregnantHours: > 0 }, 60, "Bache trächtig"); // der Keiler muss in der Nähe sein
        Note($"Bache trächtig: wirft in {server.AnimalForTest(sow)!.Value.PregnantHours / 24:0.0} Tagen");
        int before = server.AnimalsOfKindForTest(EntityKind.Pig).Length;
        server.SetLivestockForTest(sow, pregnantInHours: 0);
        await Until(() => server.AnimalsOfKindForTest(EntityKind.Pig).Length > before, 3, "Frischlinge geboren");
        await Seconds(0.3);
        // Nur die Jungen dieser Bache zählen (in der Nähe erscheinen auch wilde Rotten)
        int herd = server.AnimalForTest(sow)!.Value.Herd;
        var born = server.AnimalsOfKindForTest(EntityKind.Pig).Except(pigs).Select(id => server.AnimalForTest(id)!.Value)
            .Where(b => b.Herd == herd && b.Generation == 1).ToList();
        Note($"Geworfen: {born.Count} Frischlinge, Generation 1, zahm {born.All(b => b.Tame)}, jung {born.All(b => Livestock.IsYoung(b.Variant))}");
        if (born.Count is < 2 or > 6) Fail("Wurf nicht 2 bis 6 Frischlinge");

        // Von oben über den Zaun in die Rotte schauen, dann aus wenigen Blöcken Abstand auf die Schafherde
        server.RemoveCreaturesNearForTest(At(-19, -18).Center, 4);
        // Eine Säule trägt die Kamera, sonst fällt der Spieler vor der Aufnahme zu Boden
        async Task Pillar(BlockPos foot, int height, ushort id)
        {
            server.SetBlocks([.. Enumerable.Range(0, height).Select(i => (foot.Offset(0, i, 0), id))]);
            await Until(() => s.Client.World.GetBlock(foot.Offset(0, height - 1, 0)) == id, 3, "Kamerasäule");
        }
        var pen = At(-11, -31);
        await Pillar(pen, 6, BlockIds.Stone);
        s.Player.Body.Position = new Vec3d(pen.X + 0.5, pen.Y + 6, pen.Z + 0.5);
        await AimAt(s, At(-19, -31, -1), 8, 16, 8);
        await Seconds(0.8);
        Shot("103_wildschweine_pferch");
        await Pillar(pen, 6, BlockIds.Air);
        var flock = sheep.Select(id => s.Client.Entities.TryGetValue(id, out var e) ? e.Position : (Vec3d?)null).Where(p => p is not null).ToList();
        var look = flock.Count > 0 ? new Vec3d(flock.Average(p => p!.Value.X), flock.Average(p => p!.Value.Y), flock.Average(p => p!.Value.Z)) : At(-8, -33).Center;
        var stand = new BlockPos((int)Math.Floor(look.X) + 5, feet.Y, (int)Math.Floor(look.Z) + 2);
        await Pillar(stand, 3, BlockIds.Stone);
        s.Player.Body.Position = new Vec3d(stand.X + 0.5, stand.Y + 3, stand.Z + 0.5);
        await AimAt(s, look.ToBlockPos(), 8, 8, 8);
        await Seconds(0.6);
        Shot("104_schafherde");
        await Pillar(stand, 3, BlockIds.Air);

        // Heim in zwei Sprüngen: Mehr als 40 Blöcke auf einmal lehnt der Server ab, und die Schafe laufen manchmal weit weg
        var home = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Position = home + (s.Player.WorldPosition - home) * 0.5 + new Vec3d(0, 3, 0);
        await Seconds(0.2);
        s.Player.Body.Position = home;
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Until(() => server.PositionForTest("Probe") is { } p && (p - home).Length < 1, 3, "wieder am Ausgangspunkt");
    }
}
