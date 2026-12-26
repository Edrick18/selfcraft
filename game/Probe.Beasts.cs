using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Rassen und Verhalten der Tiere: jeder Bär mit Weibchen und Jungem nah und auf fünf Blöcke, jede Haltung (die Tiere stehen nur im Bild, der Server
/// kennt sie nicht); dann echte Tiere vom Server: ein Bär droht und geht, eine Mutter mit Jungen, ein Wolf reißt ein Schaf und frisst.
/// </summary>
public partial class Probe
{
    private async Task BeastLooks(GameSession s)
    {
        var (stand, ground) = await BeastMeadow(s);
        var shown = new List<int>();
        const double Right = 0, Left = Math.PI, Camera = -Math.PI / 2;
        // Weit vorn beginnen, damit sich die Nummern nicht mit der anderen Tierprobe treffen
        int Put(EntityKind kind, byte variant, byte breed, double away, double side, double yaw, Mood mood = Mood.Calm)
        {
            var pos = new Vec3d(stand.X - away, ground, stand.Z + side);
            var e = new ClientEntity(-50000 - ++_beastDummy, kind, pos, (float)yaw, variant, 60, BeastLook.Pack(breed, mood));
            s.Client.Entities[e.Id] = e;
            s.Entities.Add(e);
            shown.Add(e.Id);
            return e.Id;
        }
        void Clear()
        {
            foreach (int id in shown)
            {
                s.Client.Entities.Remove(id);
                s.Entities.Forget(id);
            }
            shown.Clear();
        }
        async Task Look(double height, double away, double wait = 0.7)
        {
            Face(s, new Vec3d(stand.X - away, ground + height, stand.Z));
            await Seconds(wait);
        }

        s.Player.Body.Position = stand;
        var bears = Breeds.Of(EntityKind.Bear).ToList();
        string[] names = ["braun", "schwarz", "eis"];
        foreach (var b in bears)
        {
            string name = names[b.Id];
            // nah: Weibchen, Männchen, Junges; schräg von vorn und von der Seite
            Put(b.Kind, Livestock.Female, b.Id, 4.8, -2.5, Camera - 0.75);
            Put(b.Kind, Livestock.Male, b.Id, 4.8, 0.2, Camera + 0.75);
            Put(b.Kind, Livestock.Baby, b.Id, 4.0, 2.3, Camera - 0.6);
            await Look(0.75, 4.8);
            Shot($"baer_{name}_1_vorn");
            Clear();
            Put(b.Kind, Livestock.Female, b.Id, 5.4, -1.9, Right);
            Put(b.Kind, Livestock.Male, b.Id, 5.4, 1.6, Left);
            Put(b.Kind, Livestock.Baby, b.Id, 3.6, 0.1, Right);
            await Look(0.7, 5.4);
            Shot($"baer_{name}_2_seite");
            Clear();
            // auf fünf Blöcke, so wie man ihm begegnet
            Put(b.Kind, Livestock.Male, b.Id, 5, 0, Camera + 0.5);
            await Look(1.2, 5);
            Shot($"baer_{name}_3_fuenf_bloecke");
            Clear();
            Put(b.Kind, Livestock.Male, b.Id, 2.7 * b.Size, 0.2, Camera + 0.45);
            await Look(1.0 * b.Size, 2.7);
            Shot($"baer_{name}_4_kopf");
            Clear();
            // Haltungen: aufmerksam, drohend, schleichend; fressend, ruhend, ein Kadaver des Jungen
            Put(b.Kind, Livestock.Male, b.Id, 6, -3.3, Camera + 0.8, Mood.Alert);
            Put(b.Kind, Livestock.Male, b.Id, 6, 0, Camera + 0.5, Mood.Threat);
            Put(b.Kind, Livestock.Male, b.Id, 6, 3.4, Camera - 0.9, Mood.Stalk);
            await Look(1.1, 6, 1.6);
            Shot($"baer_{name}_5_haltung");
            Clear();
            Put(b.Kind, Livestock.Female, b.Id, 5.5, -2.6, Right + 0.3, Mood.Graze);
            Put(b.Kind, Livestock.Female, b.Id, 5.5, 1.6, Left - 0.4, Mood.Rest);
            Put(b.Kind, Livestock.Baby, b.Id, 3.4, 0.1, Right - 0.2, Mood.Threat);
            int dead = -50000 - ++_beastDummy;
            var carcass = new ClientEntity(dead, EntityKind.Carcass, new Vec3d(stand.X - 3.6, ground, stand.Z + 2.4), 0.6f, (ushort)b.Kind, Remains.Pack(0.7, false, Livestock.Baby), BeastLook.Pack(b.Id, Mood.Calm));
            s.Client.Entities[dead] = carcass;
            s.Entities.Add(carcass);
            shown.Add(dead);
            await Look(0.7, 5.5, 2.2);
            Shot($"baer_{name}_6_haltung");
            Clear();
        }
        // Alle drei nebeneinander: Größe und Farbe auf Entfernung
        foreach (var b in bears) Put(b.Kind, Livestock.Male, b.Id, 9, (b.Id - 1) * 3.6, Right);
        await Look(1, 9);
        Shot("baer_7_vergleich");
        Clear();
        // Fressender und drohender Wolf mit denselben Regeln
        Put(EntityKind.Wolf, Livestock.Male, 0, 3.6, -1.6, Right + 0.3, Mood.Graze);
        Put(EntityKind.Wolf, Livestock.Female, 0, 3.6, 0.2, Camera + 0.6, Mood.Stalk);
        Put(EntityKind.Wolf, Livestock.Male, 0, 3.6, 1.9, Left - 0.3, Mood.Rest);
        await Look(0.5, 3.6, 2.2);
        Shot("wolf_haltung");
        Clear();
    }

    private int _beastDummy;

    /// <summary>Echte Tiere: Drohen und Rückzug, Mutter mit Jungen, eine Jagd; was die Tiere tun, wird mitgeschrieben.</summary>
    private async Task BeastLife(GameSession s)
    {
        var server = s.Server!;
        var (stand, ground) = await BeastMeadow(s);
        server.KeepPredatorsAwayForTest = false;
        Vec3d At(double away, double side) => new(stand.X - away, ground, stand.Z + side);
        ClientEntity? Of(int id) => s.Client.Entities.TryGetValue(id, out var e) ? e : null;
        // Sprünge über 40 Blöcke nimmt der Server vom Spieler nicht an, also setzt er ihn selbst um
        void Move(Vec3d to)
        {
            server.WalkForTest("Probe", to);
            s.Player.Body.Position = to;
        }
        // Die Jagd endet oft im Wald: der höchste Platz fünf Blöcke neben dem Kadaver, von dem aus kein Stamm vor ihm oder dem Wolf steht
        Vec3d Beside(Vec3d carcass, Vec3d eater)
        {
            var world = s.Client.World;
            bool Solid(Vec3d at) => BlockRegistry.Get(world.GetBlock(at.ToBlockPos())).Solid;
            Vec3d? best = null;
            for (int i = 0; i < 24; i++)
            {
                double turn = i * Math.PI / 12;
                for (int up = 3; up >= -3; up--)
                {
                    var at = carcass + new Vec3d(Math.Cos(turn) * 5, up + 0.1, Math.Sin(turn) * 5);
                    if (Solid(at) || Solid(at + new Vec3d(0, 1, 0))) break;
                    if (!Solid(at - new Vec3d(0, 1, 0))) continue;
                    var eye = at + new Vec3d(0, PlayerBody.EyeHeight, 0);
                    if (Clear(eye, carcass) && Clear(eye, eater) && (best is not { } b || at.Y > b.Y)) best = at;
                    break;
                }
            }
            return best ?? carcass + new Vec3d(5, 2, 1);
            bool Clear(Vec3d eye, Vec3d low)
            {
                var way = low + new Vec3d(0, 0.5, 0) - eye;
                return VoxelRaycast.Cast(world, eye, way, way.Length, id => BlockRegistry.Get(id).Solid) is null;
            }
        }
        async Task Clean()
        {
            server.RemoveCreaturesNearForTest(stand, 90);
            foreach (var r in server.RemainsForTest()) server.RemoveCreatureForTest(r.Id);
            if (s.Client.IsDead) // Tote beachtet kein Tier, danach zeigte jedes Bild etwas Falsches
            {
                Note("Die Figur ist tot und steht wieder auf");
                s.Client.Respawn();
                await Until(() => !s.Client.IsDead, 5, "wieder auf den Beinen");
            }
            server.SetHealthForTest("Probe", 100);
            Move(stand);
            await Seconds(0.8);
            await Until(() => server.PositionForTest("Probe") is { } p && (p - stand).Length < 1, 4, "wieder auf der Wiese");
        }
        // Beobachtet ein Tier: schreibt jeden Wechsel mit, sieht hin und macht bei den gewünschten ein Bild. Die Figur wird dabei laufend geheilt
        async Task<List<Act>> Observe(int id, double seconds, Func<double, bool>? each = null)
        {
            var acts = new List<Act>();
            var start = DateTime.UtcNow;
            string line = "";
            double healed = 0;
            while ((DateTime.UtcNow - start).TotalSeconds is var t && t < seconds)
            {
                await Frame();
                if (s.Client.IsDead)
                {
                    Note($"Tier {id}:{line}");
                    Fail($"die Figur ist nach {t:0.0} s gestorben, was danach zu sehen ist, gilt nicht");
                    break;
                }
                if (t >= healed)
                {
                    healed = t + 0.25;
                    server.SetHealthForTest("Probe", 100);
                }
                if (server.BeastForTest(id) is { } b)
                {
                    if (acts.Count == 0 || acts[^1] != b.Act) line += $" {t:0.0}s {b.Act} ({(b.At - s.Player.WorldPosition).Length:0.0} Blöcke)";
                    acts.Add(b.Act);
                }
                if (Of(id) is { } e) Face(s, e.Position + new Vec3d(0, 0.9, 0));
                if (each?.Invoke(t) == true) break;
            }
            Note($"Tier {id}:{line}");
            return acts;
        }

        try
        {
            // 1. Braunbär sieben Blöcke vor ihm: droht, dann Scheinangriff oder Rückzug; er bleibt stehen
            await Clean();
            int bear = server.SpawnAnimalForTest(EntityKind.Bear, Livestock.Male, At(6, 0));
            server.SetFedForTest(bear, 0.7);
            await Until(() => Of(bear) is not null, 4, "der Bär");
            bool up = false, near = false;
            var acts = await Observe(bear, 14, t =>
            {
                if (!up && Of(bear)?.Mood == Mood.Threat && server.BeastForTest(bear) is { Act: Act.Threaten } && t > 1.3) { up = true; Shot("leben_1_baer_droht"); }
                if (!near && server.BeastForTest(bear) is { Act: Act.Bluff or Act.Attack } b && (b.At - s.Player.WorldPosition).Length < 4.5) { near = true; Shot("leben_2_baer_rennt_an"); }
                return false;
            });
            if (!acts.Contains(Act.Threaten)) Fail("der Bär droht nicht");
            Shot("leben_3_danach");

            // 2. Bärin mit zwei Jungen, erst weit weg, dann zu nah
            await Clean();
            int mother = server.SpawnAnimalForTest(EntityKind.Bear, Livestock.Female, At(16, -1), herd: 77);
            int[] cubs = [server.SpawnAnimalForTest(EntityKind.Bear, Livestock.Baby, At(15, 1), herd: 77), server.SpawnAnimalForTest(EntityKind.Bear, Livestock.BabyFemale, At(17, 1.6), herd: 77)];
            server.SetFedForTest(mother, 0.7);
            await Until(() => Of(mother) is not null && cubs.All(c => Of(c) is not null), 4, "Mutter und Junge");
            await Observe(mother, 1.2);
            Shot("leben_4_mutter_und_junge");
            bool away = false;
            await Observe(mother, 6, t => { if (!away && t > 3.5) { away = true; Shot("leben_5_mutter_geht"); } return false; });
            await Clean();
            mother = server.SpawnAnimalForTest(EntityKind.Bear, Livestock.Female, At(11, -1), herd: 78);
            cubs = [server.SpawnAnimalForTest(EntityKind.Bear, Livestock.Baby, At(7.5, 1), herd: 78), server.SpawnAnimalForTest(EntityKind.Bear, Livestock.BabyFemale, At(8, -1.5), herd: 78)];
            server.SetFedForTest(mother, 0.7);
            await Until(() => Of(mother) is not null, 4, "Mutter und Junge nah");
            int shots = 0;
            acts = await Observe(mother, 4, t => { if (shots < 4 && t > 0.6 + shots * 0.7) Shot($"leben_6_mutter_greift_an_{++shots}"); return false; });
            if (!acts.Contains(Act.Attack)) Fail("die Bärin verteidigt ihre Jungen nicht");

            // 3. Eisbär pirscht sich an
            await Clean();
            int polar = server.SpawnAnimalForTest(EntityKind.Bear, Livestock.Male, At(22, 2), breed: Breeds.Polar);
            server.SetFedForTest(polar, 0.6);
            await Until(() => Of(polar) is not null, 4, "der Eisbär");
            shots = 0;
            await Observe(polar, 9, t =>
            {
                if (shots == 0 && t > 2) { shots++; Shot("leben_7_eisbaer_schleicht"); }
                if (shots == 1 && server.BeastForTest(polar) is { Act: Act.Attack } b && (b.At - s.Player.WorldPosition).Length < 6) { shots++; Shot("leben_8_eisbaer_greift_an"); }
                return shots >= 2 && t > 5;
            });

            // 4. Hungriger Wolf und ein Schaf, der Spieler steht abseits und schleicht nicht
            bool caught = false;
            for (int round = 0; round < 5 && !caught; round++)
            {
                await Clean();
                int sheep = server.SpawnAnimalForTest(EntityKind.Sheep, Livestock.Female, At(16, 3)), wolf = server.SpawnAnimalForTest(EntityKind.Wolf, Livestock.Male, At(19, -9));
                server.SetFedForTest(wolf, 0.1);
                await Until(() => Of(sheep) is not null && Of(wolf) is not null, 4, "Wolf und Schaf");
                bool chase = false;
                await Observe(wolf, 25, t =>
                {
                    if (!chase && server.BeastForTest(wolf) is { Prey: >= 0 } b && server.BeastForTest(sheep) is { } p && (b.At - p.At).Length < 4) { chase = true; Shot($"leben_9_jagd_{round}"); }
                    return server.RemainsForTest().Length > 0;
                });
                caught = server.RemainsForTest().Length > 0;
                Note($"Jagd {round + 1}: {(caught ? "gerissen" : "entkommen")}");
                if (!caught) continue;
                await Observe(wolf, 7);
                var left = server.RemainsForTest()[0];
                Note($"Kadaver zu {left.Eaten:P0} gefressen, Wolf satt zu {server.BeastForTest(wolf)?.Fed:P0}");
                // hohes Gras und Farn verdeckten beide
                var mown = left.At.ToBlockPos();
                server.SetBlocks([.. from x in Enumerable.Range(-6, 13) from y in Enumerable.Range(-3, 7) from z in Enumerable.Range(-6, 13)
                    let at = mown.Offset(x, y, z) where s.Client.World.GetBlock(at) is var id && id != BlockIds.Air && !BlockRegistry.Get(id).Solid && !BlockRegistry.IsLiquid(id) select (at, BlockIds.Air)]);
                // Aus der Nähe ließe er den Kadaver liegen und ginge auf den Spieler los: sofort ansehen
                var beside = Beside(left.At, server.BeastForTest(wolf)?.At ?? left.At);
                Move(beside);
                await Until(() => (s.Player.WorldPosition - beside).Length < 4 && Of(wolf) is { } e && (e.Position - s.Player.WorldPosition).Length < 10, 3, "neben dem fressenden Wolf");
                await Observe(wolf, 0.3);
                Shot("leben_10_wolf_frisst");
            }
            if (!caught) Fail("der Wolf hat in fünf Jagden nichts erwischt");
        }
        finally
        {
            await Clean();
            server.KeepPredatorsAwayForTest = true;
        }
    }

    /// <summary>Ebene Wiese von 44 × 31 Blöcken, der Spieler am Rand mit Blick nach −X; liefert seinen Platz und die Höhe des Bodens.</summary>
    private async Task<(Vec3d Stand, double Ground)> BeastMeadow(GameSession s)
    {
        var server = s.Server!;
        s.Client.SendChat("/zeit 10");
        s.Client.SendChat("/wetter klar");
        var feet = _beastFeet ??= s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);
        var stage = new List<(BlockPos, ushort)>();
        for (int a = -46; a <= -3; a++)
        for (int sd = -38; sd <= -8; sd++)
        {
            stage.Add((At(a, sd, -1), Soil.Grass(2)));
            for (int up = 0; up <= 9; up++) stage.Add((At(a, sd, up), BlockIds.Air));
        }
        server.SetBlocks([.. stage]);
        await Until(() => s.Client.World.GetBlock(At(-46, -8, -1)) == Soil.Grass(2), 8, "Wiese für die Tiere");
        var stand = new Vec3d(feet.X - 5.5, feet.Y, feet.Z - 22.5);
        s.Player.Body.Position = stand + new Vec3d(0, 3, 0);
        await Seconds(0.3);
        s.Player.Body.Position = stand;
        server.RemoveCreaturesNearForTest(stand, 90);
        await Until(() => server.PositionForTest("Probe") is { } p && (p - stand).Length < 1, 4, "auf der Wiese");
        await Seconds(1);
        return (stand, feet.Y);
    }

    private BlockPos? _beastFeet;

    private static void Face(GameSession s, Vec3d at)
    {
        var d = at - s.Player.Body.Eye;
        s.Player.Body.Yaw = Math.Atan2(-d.X, -d.Z);
        s.Player.Body.Pitch = Math.Asin(Math.Clamp(d.Y / Math.Max(0.01, d.Length), -1, 1));
    }
}
