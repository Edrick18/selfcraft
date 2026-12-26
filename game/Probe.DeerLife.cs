using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;

namespace Selfcraft.Game;

/// <summary>
/// Echte Hirsche und Wölfe vom Server: Ein Elch droht, scharrt und stößt zu, eine Elchkuh steht vor ihrem Kalb, Rehe sehen her und springen davon, Rentiere
/// fliehen geschlossen, ein Polarwolf kommt neugierig heran. Was die Tiere tun, wird mitgeschrieben.
/// </summary>
public partial class Probe
{
    private async Task DeerLife(GameSession s)
    {
        var server = s.Server!;
        var (stand, ground) = await BeastMeadow(s);
        server.KeepPredatorsAwayForTest = false;
        Vec3d At(double away, double side) => new(stand.X - away, ground, stand.Z + side);
        ClientEntity? Of(int id) => s.Client.Entities.TryGetValue(id, out var e) ? e : null;
        void Move(Vec3d to)
        {
            server.WalkForTest("Probe", to);
            s.Player.Body.Position = to;
        }
        async Task Clean()
        {
            server.RemoveCreaturesNearForTest(stand, 90);
            server.SetHealthForTest("Probe", 100);
            Move(stand);
            await Seconds(0.8);
            await Until(() => server.PositionForTest("Probe") is { } p && (p - stand).Length < 1, 4, "wieder auf der Wiese");
        }
        async Task<int[]> Put(byte breed, int herd, EntityKind kind, params (byte Variant, double Away, double Side)[] who)
        {
            await Clean();
            int[] ids = [.. who.Select(w => server.SpawnAnimalForTest(kind, w.Variant, At(w.Away, w.Side), herd: herd, breed: breed))];
            foreach (int id in ids) server.SetFedForTest(id, 0.9);
            await Until(() => ids.All(id => Of(id) is not null), 4, $"{Breeds.Of(kind, breed)!.Name} im Spiel");
            return ids;
        }
        // Sieht dem Tier zu, schreibt jeden Wechsel mit und heilt die Figur dabei; each beendet mit true
        async Task<HashSet<Act>> Observe(string what, int id, double seconds, double height, Func<double, Act, double, bool> each)
        {
            var acts = new HashSet<Act>();
            var start = DateTime.UtcNow;
            string line = "";
            Act? last = null;
            double healed = 0;
            while ((DateTime.UtcNow - start).TotalSeconds is var t && t < seconds)
            {
                await Frame();
                if (s.Client.IsDead) { Fail($"{what}: die Figur ist nach {t:0.0} s gestorben"); break; }
                if (t >= healed)
                {
                    healed = t + 0.25;
                    server.SetHealthForTest("Probe", 100);
                }
                if (server.BeastForTest(id) is not { } b) continue;
                double far = (b.At - s.Player.WorldPosition).Length;
                if (last != b.Act) line += $" {t:0.0}s {b.Act} ({far:0.0} Blöcke)";
                last = b.Act;
                acts.Add(b.Act);
                if (Of(id) is { } e) Face(s, e.Position + new Vec3d(0, height, 0));
                if (each(t, b.Act, far)) break;
            }
            Note($"{what}:{line}");
            return acts;
        }

        try
        {
            // 1. Elchbulle: drohen, scharren, rennen, stoßen
            var bull = await Put(Breeds.Moose, 0, EntityKind.Deer, (Livestock.Male, 4.1, 0.4));
            int shots = 0;
            double began = -1;
            var acts = await Observe("Elchbulle", bull[0], 9, 1.2, (t, act, far) =>
            {
                if (act == Act.Threaten && began < 0) began = t;
                if (began >= 0 && shots < 3 && act == Act.Threaten && t > began + 0.7 + shots * 0.35) Shot($"leben_1_elch_droht_{++shots}");
                if (act == Act.Attack && far < 3.2 && shots < 5) Shot($"leben_2_elch_stoesst_{++shots}");
                return act == Act.Avoid;
            });
            if (!acts.Contains(Act.Threaten) || !acts.Contains(Act.Attack)) Fail("der Elch droht nicht oder greift nicht an");

            // 2. Elchkuh und Kalb, weit genug weg: Sie sieht her und grast
            var family = await Put(Breeds.Moose, 81, EntityKind.Deer, (Livestock.Female, 13, -1.5), (Livestock.Baby, 12, 1));
            bool seen = false;
            acts = await Observe("Elchkuh mit Kalb", family[0], 5, 1, (t, act, _) => { if (!seen && t > 1.5) { seen = true; Shot("leben_3_elchkuh_und_kalb"); } return false; });
            if (acts.Contains(Act.Flee)) Fail("die Elchkuh flieht");

            // 3. Rehe sehen her und springen davon, sobald er auf sie zugeht
            var roes = await Put(Breeds.Roe, 82, EntityKind.Deer, (Livestock.Female, 13, -1), (Livestock.Male, 15, 2), (Livestock.Baby, 14, 0.5));
            (seen, bool hop) = (false, false);
            acts = await Observe("Reh", roes[0], 8, 0.6, (t, act, far) =>
            {
                if (!seen && t > 1.2) { seen = true; Shot("leben_4_rehe_sehen_her"); }
                if (t > 2 && act != Act.Flee) Move(new Vec3d(stand.X - Math.Min(8, (t - 2) * 3), stand.Y, stand.Z)); // geht auf sie zu
                if (!hop && act == Act.Flee && Of(roes[0]) is { } e && e.Position.Y > ground + 0.3) { hop = true; Shot("leben_5_rehe_fliehen"); }
                return act == Act.Flee && far > 24;
            });
            if (!acts.Contains(Act.Flee) || !hop) Fail("das Reh flieht nicht in Sprüngen");

            // 4. Rentiere: geschlossen hinter dem Leittier
            var reindeer = await Put(Breeds.Reindeer, 83, EntityKind.Deer, (Livestock.Female, 15, -8), (Livestock.Female, 17, -3), (Livestock.Male, 16, 2), (Livestock.Female, 18, 6), (Livestock.Baby, 17, -6));
            seen = false;
            acts = await Observe("Rentier", reindeer[0], 5, 0.8, (t, act, far) => { if (!seen && far > 21) { seen = true; Shot("leben_6_rentiere_fliehen"); } return false; });
            if (!acts.Contains(Act.Flee)) Fail("die Rentiere fliehen nicht");

            // 5. Polarwolf: kommt bis auf acht Blöcke, sieht zu und geht
            var wolf = await Put(Breeds.White, 0, EntityKind.Wolf, (Livestock.Male, 16, 1));
            seen = false;
            acts = await Observe("Polarwolf", wolf[0], 24, 0.6, (t, act, far) =>
            {
                if (!seen && act == Act.Watch && far < 9) { seen = true; Shot("leben_7_polarwolf_neugierig"); }
                return act == Act.Avoid;
            });
            if (!seen || acts.Contains(Act.Attack)) Fail("der Polarwolf kommt nicht heran oder greift satt an");
        }
        finally
        {
            await Clean();
            server.KeepPredatorsAwayForTest = true;
        }
    }
}
