using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Echte Monster vom Server und das Licht: Neben einer Fackel ist der Spieler sicher, die Monster lauern am Rand; ist sie weg, greifen sie an;
/// steht sie wieder, weichen sie zurück; eine Fackel in der Hand hält sie ebenso fern.
/// </summary>
public partial class Probe
{
    private async Task MonsterLight(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        var home = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);

        // Ebene Wiese, in der Mitte der Spieler neben seiner Fackel; es ist tiefe Nacht
        var stage = new List<(BlockPos, ushort)>();
        for (int a = -46; a <= -3; a++)
        for (int sd = -38; sd <= -8; sd++)
        {
            stage.Add((At(a, sd, -1), Soil.Grass(2)));
            for (int up = 0; up <= 7; up++) stage.Add((At(a, sd, up), BlockIds.Air));
        }
        server.SetBlocks([.. stage]);
        await Until(() => s.Client.World.GetBlock(At(-46, -8, -1)) == Soil.Grass(2), 8, "Wiese für die Monster");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 0");
        s.Client.SendChat("/heilen");
        await Until(() => s.Client.Calendar.HourOfDay is < 1 or > 23, 4, "Mitternacht");
        var bag = s.Client.Inventory.Snapshot();
        int free = Array.FindIndex(bag, 0, 9, x => x.IsEmpty || BlockRegistry.Exists(x.Id) && BlockRegistry.Get(x.Id).LightEmission == 0);
        s.Client.SelectSlot(Math.Max(0, free));
        var torch = At(-22, -23);
        var stand = new Vec3d(torch.X + 0.5, feet.Y, torch.Z + 1.5);
        server.SetBlocks([(torch, BlockIds.Torch)]);
        s.Player.Body.Position = stand;
        server.RemoveCreaturesNearForTest(stand, 60);
        await Until(() => server.PositionForTest("Probe") is { } p && (p - stand).Length < 1, 4, "neben der Fackel");
        await Seconds(1);
        server.KeepPredatorsAwayForTest = false;

        List<ClientEntity> Monsters() => [.. s.Client.Entities.Values.Where(e => Creatures.TryGet(e.Kind)?.Category == CreatureCategory.Monster && (e.Position - stand).Length < 40)];
        double LightAt(Vec3d at)
        {
            var p = (at + new Vec3d(0, 0.5, 0)).ToBlockPos();
            var (sky, block) = LightRegion.At(s.Client.World, p.X, p.Y, p.Z);
            return Darkness.Light(sky, s.Client.Calendar.Daylight, block);
        }
        void Face(Vec3d at, double height)
        {
            var d = at + new Vec3d(0, height, 0) - s.Player.Body.Eye;
            s.Player.Body.Yaw = Math.Atan2(-d.X, -d.Z);
            s.Player.Body.Pitch = Math.Asin(d.Y / d.Length);
        }
        void Watch()
        {
            var near = Monsters().OrderBy(m => (m.Position - s.Player.WorldPosition).Length).Take(2).ToList();
            if (near.Count == 0) return;
            var middle = near.Aggregate(Vec3d.Zero, (sum, m) => sum + m.Position * (1.0 / near.Count));
            Face(middle, 0.7);
        }
        float Health() => s.Client.Stats?.Health ?? 0;

        server.SpawnWildForTest(EntityKind.Mudwalker, new Vec3d(stand.X - 13, feet.Y + 0.05, stand.Z - 1));
        server.SpawnWildForTest(EntityKind.Crawler, new Vec3d(stand.X - 12, feet.Y + 0.05, stand.Z + 3));
        await Until(() => Monsters().Count >= 2, 5, "zwei Monster");

        // 1. Im Licht der Fackel: niemand kommt, niemand schlägt zu
        async Task<(double Nearest, double Brightest)> Safe(double seconds, Action<double>? each = null)
        {
            float health = Health();
            double nearest = double.PositiveInfinity, brightest = 0;
            int strikes = s.Entities.StrikeCount;
            var start = DateTime.UtcNow;
            while ((DateTime.UtcNow - start).TotalSeconds is var t && t < seconds)
            {
                await Frame();
                Watch();
                each?.Invoke(t);
                foreach (var m in Monsters())
                {
                    nearest = Math.Min(nearest, (m.Position - s.Player.WorldPosition).Length);
                    if (t > 2) brightest = Math.Max(brightest, LightAt(m.Position));
                }
            }
            if (Health() < health - 0.01f) Fail($"im Licht verletzt: Leben {health:0.0} auf {Health():0.0}");
            if (s.Entities.StrikeCount != strikes) Fail("ein Monster holt aus, obwohl der Spieler im Licht steht");
            return (nearest, brightest);
        }
        int shot = 0;
        var (near1, bright1) = await Safe(11, t =>
        {
            if (shot < 3 && t > 3 + shot * 3.5) Shot($"monsterlicht_1_lauern_{++shot}");
        });
        Note($"Neben der Fackel: nächstes Monster {near1:0.0} Blöcke entfernt, hellste Stelle eines Monsters {bright1:0.0} von 15");
        if (bright1 > Darkness.MaxLight + 1) Fail($"ein Monster steht bei Licht {bright1:0.0}");

        // 2. Fackel weg: Jetzt greifen sie an
        float before = Health();
        int struck = s.Entities.StrikeCount;
        server.SetBlocks([(torch, BlockIds.Air)]);
        await Until(() =>
        {
            Watch();
            return s.Entities.StrikeCount > struck;
        }, 14, "ohne Licht holt ein Monster aus");
        await Seconds(0.24);
        Shot("monsterlicht_2_angriff");
        await Until(() =>
        {
            Watch();
            return Health() < before - 0.1f;
        }, 6, "ohne Licht wird der Spieler verletzt");
        for (int i = 2; i <= 3; i++)
        {
            struck = s.Entities.StrikeCount;
            await Until(() =>
            {
                Watch();
                return s.Entities.StrikeCount > struck;
            }, 6, "sie greifen weiter an");
            await Seconds(0.12);
            Shot($"monsterlicht_2_angriff_{i}");
        }

        // 3. Fackel wieder da: Sie krümmen sich und weichen ins Dunkle zurück
        server.SetBlocks([(torch, BlockIds.Torch)]);
        await Until(() => s.Client.World.GetBlock(torch) == BlockIds.Torch, 3, "die Fackel brennt wieder");
        s.Client.SendChat("/heilen");
        await Seconds(0.45);
        Watch();
        Shot("monsterlicht_3_weichen_1");
        await Seconds(0.5);
        Watch();
        Shot("monsterlicht_3_weichen_2");
        await Until(() =>
        {
            Watch();
            return Monsters().All(m => LightAt(m.Position) <= Darkness.MaxLight);
        }, 8, "alle Monster sind zurück im Dunkeln");
        await Safe(4);
        Shot("monsterlicht_3_weichen_3");

        // 4. Fackel in der Hand statt am Boden
        s.Client.SendChat("/gib fackel");
        await Until(() => Array.FindIndex(s.Client.Inventory.Snapshot(), 0, 9, x => x.Id == BlockIds.Torch) >= 0, 4, "Fackel in der Leiste");
        s.Client.SelectSlot(Array.FindIndex(s.Client.Inventory.Snapshot(), 0, 9, x => x.Id == BlockIds.Torch));
        await Seconds(0.6);
        if (s.Client.Inventory.SelectedStack.Id != BlockIds.Torch) Fail("die Fackel ist nicht in der Hand");
        server.SetBlocks([(torch, BlockIds.Air)]);
        var (near4, _) = await Safe(6);
        Shot("monsterlicht_4_in_der_hand");
        Note($"Mit der Fackel in der Hand: nächstes Monster {near4:0.0} Blöcke entfernt");
        if (near4 < 5) Fail($"ein Monster kommt der Fackel in der Hand auf {near4:0.0} Blöcke nahe");

        // 5. Wer sie trifft, den schützt das Licht nicht mehr: Sie kommen zu ihm, schlagen zu und verbrennen dabei langsam
        server.SetBlocks([(torch, BlockIds.Torch)]);
        s.Client.SelectSlot(Math.Max(0, free));
        foreach (var kind in (EntityKind[])[EntityKind.Mudwalker, EntityKind.Crawler, EntityKind.Spitter, EntityKind.Hulk])
        {
            // Es ist Nacht: Von selbst können jederzeit weitere erscheinen, darum zählt nur das eine
            server.RemoveCreaturesNearForTest(stand, 60);
            string who = Creatures.Get(kind).Name;
            int id = server.SpawnWildForTest(kind, new Vec3d(stand.X - 8.5, feet.Y + 0.05, stand.Z - 0.5));
            await Until(() => s.Client.Entities.ContainsKey(id), 4, $"{who} ist da");
            double brightest = 0;
            float pain = 0;
            double See()
            {
                if (!s.Client.Entities.TryGetValue(id, out var m)) return 0;
                Face(m.Position, 0.7);
                double light = LightAt(m.Position);
                (brightest, pain) = (Math.Max(brightest, light), Math.Max(pain, s.Entities.PainOf(id)));
                return light;
            }
            server.HitFromAfarForTest("Probe", id, 0.1f);
            server.SetHealthForTest("Probe", 100);
            struck = s.Entities.StrikeCount;
            before = Health();
            await Until(() => { See(); return s.Entities.StrikeCount > struck; }, 12, $"{who} holt im Licht aus");
            for (int i = 0; i < 8; i++)
            {
                await Frame();
                See();
            }
            Shot($"monsterlicht_5_wut_{kind}");
            await Until(() => { See(); return Health() < before - 0.1f; }, 8, $"{who} trifft den Spieler im Licht");
            for (int i = 0; i < 30; i++)
            {
                await Seconds(0.1);
                See();
            }
            Note($"{who} wütend: Licht bis {brightest:0.0}, Qual bis {pain:0.0}, Leben {(server.MonsterMoodForTest(id)?.Health ?? 0) / Creatures.Get(kind).Health:P0}");
            if (brightest <= Darkness.MaxLight) Fail($"{who} geht trotz der Wut nicht ins Licht");
            server.MonsterMoodForTest(id, fury: 0.1);
            await Until(() => See() <= Darkness.MaxLight, 10, $"{who} flieht nach der Wut ins Dunkle");
            server.SetHealthForTest("Probe", 100);
        }

        server.KeepPredatorsAwayForTest = true;
        server.RemoveCreaturesNearForTest(stand, 60);
        s.Client.SelectSlot(Math.Max(0, free));
        s.Client.SendChat("/zeit 10");
        s.Client.SendChat("/heilen");
        s.Player.Body.Position = home + new Vec3d(0, 0.2, 0);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Until(() => server.PositionForTest("Probe") is { } p && (p - home).Length < 1.5, 4, "wieder am Ausgangspunkt");
    }
}
