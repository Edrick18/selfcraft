using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Echte Dornspucker, Huscher und Erzrücken vom Server gegen den Spieler bei Nacht: Der Dorn fliegt und trifft, die Meute beißt und springt
/// zurück, der Boden bebt. Eine Fackel beendet jeden Kampf.
/// </summary>
public partial class Probe
{
    private async Task MonsterFights(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        var home = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);

        var stage = new List<(BlockPos, ushort)>();
        for (int a = -46; a <= -3; a++)
        for (int sd = -38; sd <= -8; sd++)
        {
            stage.Add((At(a, sd, -1), Soil.Grass(2)));
            for (int up = 0; up <= 7; up++) stage.Add((At(a, sd, up), BlockIds.Air));
        }
        server.SetBlocks([.. stage]);
        await Until(() => s.Client.World.GetBlock(At(-46, -8, -1)) == Soil.Grass(2), 8, "Wiese für den Kampf");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 0");
        s.Client.SendChat("/heilen");
        await Until(() => s.Client.Calendar.HourOfDay is < 1 or > 23, 4, "Mitternacht");
        int free = Array.FindIndex(s.Client.Inventory.Snapshot(), 0, 9, x => x.IsEmpty || BlockRegistry.Exists(x.Id) && BlockRegistry.Get(x.Id).LightEmission == 0);
        s.Client.SelectSlot(Math.Max(0, free));
        var middle = At(-22, -23);
        var stand = new Vec3d(middle.X + 0.5, feet.Y, middle.Z + 0.5);
        // zwei Fackeln weit an den Seiten: Man sieht etwas, und der Spieler steht trotzdem im Dunkeln
        (BlockPos, ushort)[] glimmer = [(middle.Offset(-3, 0, -8), BlockIds.Torch), (middle.Offset(-3, 0, 8), BlockIds.Torch)];
        server.SetBlocks(glimmer);
        s.Player.Body.Position = stand;
        server.RemoveCreaturesNearForTest(stand, 60);
        await Until(() => server.PositionForTest("Probe") is { } p && (p - stand).Length < 1, 4, "am Platz");
        await Seconds(1);
        server.KeepPredatorsAwayForTest = false;

        void Face(Vec3d at, double height)
        {
            var d = at + new Vec3d(0, height, 0) - s.Player.Body.Eye;
            s.Player.Body.Yaw = Math.Atan2(-d.X, -d.Z);
            s.Player.Body.Pitch = Math.Asin(d.Y / d.Length);
        }
        float Health() => s.Client.Stats?.Health ?? 0;
        List<Vec3d> Of(EntityKind kind) => [.. s.Client.Entities.Values.Where(e => e.Kind == kind && (e.Position - stand).Length < 40).Select(e => e.Position)];
        void Watch(EntityKind kind, double height)
        {
            var at = Of(kind).OrderBy(p => (p - s.Player.WorldPosition).Length).FirstOrDefault(stand - new Vec3d(5, 0, 0));
            Face(at, height);
        }
        // hält den Spieler auf seinem Platz: Ein Rückstoß trüge ihn sonst ins Licht der Seitenfackeln
        void Stay() => s.Player.Body.Position = stand with { Y = s.Player.Body.Position.Y };

        // 1. Der Dornspucker: Er bläht sich auf, der Dorn fliegt, trifft und verletzt
        server.SpawnWildForTest(EntityKind.Spitter, stand - new Vec3d(7, 0, 0));
        // so nah schießt er, noch ehe er hier zu sehen ist: Der erste Dorn zählt nicht, das Bild zeigt den zweiten Schuss
        await Until(() => { Watch(EntityKind.Spitter, 0.9); Stay(); return Of(EntityKind.Spitter).Count > 0 && Health() < 14.5f; }, 10, "der erste Dorn");
        s.Client.SendChat("/heilen");
        await Until(() => { Watch(EntityKind.Spitter, 0.9); Stay(); return Health() > 14.9f; }, 4, "geheilt");
        float before = Health();
        int struck = s.Entities.StrikeCount;
        await Until(() => { Watch(EntityKind.Spitter, 0.9); return s.Entities.StrikeCount > struck; }, 10, "der Dornspucker holt aus");
        await Seconds(0.45);
        Shot("kampf_dorn_1_ausholen");
        if (Health() < before - 0.1f) Fail("beim Ausholen fehlt schon Leben");
        await Until(() => { Watch(EntityKind.Spitter, 0.9); return Of(EntityKind.Projectile).Any(p => (p - stand).Length is > 2 and < 6.5); }, 6, "der Dorn fliegt");
        Shot("kampf_dorn_2_flug");
        await Until(() => { Watch(EntityKind.Spitter, 0.9); Stay(); return Health() < before - 0.1f; }, 12, "der Dorn verletzt");
        Note($"Dorn: Leben {before:0.0} auf {Health():0.0}, Dornspucker {(Of(EntityKind.Spitter)[0] - stand).Length:0.0} Blöcke entfernt");
        if ((Of(EntityKind.Spitter)[0] - stand).Length < 4.5) Fail("der Dornspucker hält keinen Abstand");
        await Calm(EntityKind.Spitter);

        // 2. Die Huscher: zu dritt, sie beißen und springen zurück
        before = Health();
        if (!server.SpawnMonsterForTest(EntityKind.Scurrier, stand - new Vec3d(8, 0, 0))) Fail("die Meute passt nicht hin");
        await Until(() => Of(EntityKind.Scurrier).Count == MonsterNights.PackSize, 4, "drei Huscher");
        struck = s.Entities.StrikeCount;
        await Until(() => { Watch(EntityKind.Scurrier, 0.25); Stay(); return s.Entities.StrikeCount > struck; }, 12, "ein Huscher schnellt vor");
        await Seconds(0.2);
        Shot("kampf_huscher_1_biss");
        await Until(() => { Watch(EntityKind.Scurrier, 0.25); Stay(); return Health() < before - 0.1f; }, 12, "ein Huscher beißt");
        await Seconds(0.5);
        Watch(EntityKind.Scurrier, 0.3);
        await Frame();
        Shot("kampf_huscher_2_kreisen");
        Note($"Huscher: Leben {before:0.0} auf {Health():0.0}");
        await Calm(EntityKind.Scurrier);

        // 3. Der Erzrücken: Er richtet sich auf, dann bebt der Boden, Staub läuft im Ring
        before = Health();
        server.SpawnWildForTest(EntityKind.Hulk, stand - new Vec3d(7, 0, 0));
        struck = s.Entities.StrikeCount;
        await Until(() => { Watch(EntityKind.Hulk, 0.9); Stay(); return s.Entities.StrikeCount > struck; }, 14, "der Erzrücken holt aus");
        await Seconds(0.55);
        Shot("kampf_erz_1_aufrichten");
        int specks = s.Particles.Sim.Count;
        await Until(() => s.Particles.Sim.Count > specks + 40, 2, "der Boden bebt, Staub steigt auf");
        await Seconds(0.12);
        Shot("kampf_erz_2_beben");
        await Until(() => Health() < before - 1, 3, "das Beben verletzt");
        Note($"Erzrücken: Leben {before:0.0} auf {Health():0.0}");
        await Calm(EntityKind.Hulk);

        // 4. Das Lexikon nennt sie
        s.OpenLexicon("guide:monster");
        await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:monster", 3, "Lexikon: Monster");
        await Seconds(0.4);
        if (s.LexiconScreen.Overflow() is { } problem) Fail($"Lexikon, Monster: {problem}");
        Shot("kampf_lexikon_1");
        s.LexiconScreen.ScrollForProbe(420);
        await Seconds(0.3);
        Shot("kampf_lexikon_2");
        s.CloseLexicon();

        // und der Dorn als Beute: im Inventar und am Bogen
        var kept = s.Client.Inventory.Snapshot();
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.SimpleBow, 1));
        server.SetSlotForTest("Probe", 1, new ItemStack(ItemIds.Thorn, 12));
        await Until(() => s.Client.Inventory[1].Id == ItemIds.Thorn, 3, "Dornen im Gepäck");
        s.Client.SendChat("/zeit 11");
        s.Client.SelectSlot(1);
        s.Player.Body.Pitch = 0;
        await Seconds(1.2);
        Shot("kampf_dorn_hand");
        for (int i = 0; i < 2; i++) server.SetSlotForTest("Probe", i, kept[i]);

        server.KeepPredatorsAwayForTest = true;
        server.SetBlocks([.. glimmer.Select(g => (g.Item1, BlockIds.Air))]);
        server.RemoveCreaturesNearForTest(stand, 60);
        s.Client.SendChat("/zeit 10");
        s.Client.SendChat("/heilen");
        s.Player.Body.Position = home + new Vec3d(0, 0.2, 0);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Until(() => server.PositionForTest("Probe") is { } p && (p - home).Length < 1.5, 4, "wieder am Ausgangspunkt");

        // Eine Fackel neben dem Spieler: Der Kampf ist vorbei, niemand tut ihm mehr etwas. Dann neuer Anfang
        async Task Calm(EntityKind kind)
        {
            var torch = middle.Offset(1, 0, 0);
            server.SetBlocks([(torch, BlockIds.Torch)]);
            await Until(() => s.Client.World.GetBlock(torch) == BlockIds.Torch, 3, "die Fackel brennt");
            await Seconds(0.4);
            s.Client.SendChat("/heilen");
            await Seconds(0.3);
            float health = Health();
            await Seconds(3);
            if (Health() < health - 0.01f) Fail($"{Creatures.Get(kind).Name} verletzt im Licht: Leben {health:0.0} auf {Health():0.0}");
            Watch(kind, 0.7);
            await Frame();
            Shot($"kampf_licht_{kind.ToString().ToLowerInvariant()}");
            server.RemoveCreaturesNearForTest(stand, 60);
            server.SetBlocks([(torch, BlockIds.Air)]);
            s.Player.Body.Position = stand;
            await Until(() => Of(kind).Count == 0 && s.Client.World.GetBlock(torch) == BlockIds.Air, 5, "neuer Anfang");
            await Seconds(0.6);
        }
    }
}
