using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Echte Schweine, Hasen, Rinder, Schafe und Ziegen vom Server: Wildschweine traben davon, ein Feldhase drückt sich, Auerochsen schließen den Ring um ihre
/// Kälber, Bisons rennen los, Dickhornwidder prallen zusammen, ein Steinbock klettert die Felswand hinauf. Was die Tiere tun, wird mitgeschrieben.
/// </summary>
public partial class Probe
{
    private async Task GrazerLife(GameSession s)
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
            // 1. Eine Bache mit Frischlingen trabt davon
            var sows = await Put(Breeds.Boar, 91, EntityKind.Pig, (Livestock.Female, 12, -1), (Livestock.Female, 13, 2), (Livestock.Baby, 13, 0.5));
            bool seen = false;
            var acts = await Observe("Bache", sows[1], 6, 0.5, (t, act, far) => { if (!seen && act == Act.Avoid && far > 13) { seen = true; Shot("wesen_1_wildschweine_traben"); } return seen && t > 4; });
            if (!acts.Contains(Act.Avoid)) Fail("die Bache weicht nicht aus");

            // 2. Der Feldhase liegt flach, bis man fast vor ihm steht
            var hare = await Put(Breeds.FieldHare, 0, EntityKind.Hare, ((byte)0, 5, 0));
            (seen, bool runs) = (false, false);
            acts = await Observe("Feldhase", hare[0], 9, 0.2, (t, act, far) =>
            {
                if (!seen && act == Act.Watch && t > 1.5) { seen = true; Shot("wesen_2_hase_drueckt_sich"); }
                if (t > 2 && act != Act.Flee) Move(new Vec3d(stand.X - Math.Min(4, (t - 2) * 3), stand.Y, stand.Z));
                if (!runs && act == Act.Flee && far > 4) { runs = true; Shot("wesen_3_hase_flieht"); }
                return act == Act.Flee && far > 14;
            });
            if (!seen || !runs) Fail("der Hase drückt sich nicht oder flieht nicht");

            // 3. Auerochsen: der Ring um die Kälber
            var ring = await Put(Breeds.Aurochs, 92, EntityKind.Cattle, (Livestock.Female, 11, -3), (Livestock.Female, 15, 3), (Livestock.Male, 16, -2), (Livestock.Female, 11, 4), (Livestock.Female, 17, 1), (Livestock.Baby, 13.5, 0), (Livestock.BabyFemale, 14, 1.5));
            seen = false;
            acts = await Observe("Auerochse", ring[0], 7, 0.8, (t, act, far) => { if (!seen && act == Act.Guard && t > 4) { seen = true; Shot("wesen_4_auerochsen_im_ring"); } return false; });
            if (!seen) Fail("die Auerochsen stellen sich nicht um die Kälber");

            // 4. Bisons: Die ganze Herde rennt
            var bisons = await Put(Breeds.Bison, 93, EntityKind.Cattle, (Livestock.Female, 13, -6), (Livestock.Female, 14, -2), (Livestock.Male, 17, 1), (Livestock.Female, 14, 5), (Livestock.Female, 18, -5), (Livestock.Female, 17, 6));
            seen = false;
            acts = await Observe("Bisonkuh", bisons[1], 8, 0.8, (t, act, far) =>
            {
                if (t > 1 && act != Act.Flee) Move(new Vec3d(stand.X - Math.Min(8, (t - 1) * 3), stand.Y, stand.Z));
                if (!seen && act == Act.Flee && far > 14) { seen = true; Shot("wesen_5_bisons_rennen"); }
                return act == Act.Flee && far > 28;
            });
            if (!seen) Fail("die Bisons rennen nicht");

            // 5. Steinbock an einer drei Blöcke hohen Felswand
            var foot = At(16, -8).ToBlockPos();
            server.FillForTest(new BlockPos(foot.X - 5, foot.Y, foot.Z), new BlockPos(foot.X, foot.Y + 2, foot.Z + 16), BlockIds.Stone);
            var ibex = await Put(Breeds.AlpineIbex, 0, EntityKind.Goat, (Livestock.Male, 13, 0));
            if (server.PenOfForTest(ibex[0], look: true)?.Penned != false) Fail("der Steinbock gilt als eingesperrt und klettert deshalb nicht");
            (seen, runs) = (false, false);
            acts = await Observe("Steinbock", ibex[0], 10, 0.6, (t, act, far) =>
            {
                double up = Of(ibex[0]) is { } e ? e.Position.Y - ground : 0;
                if (!runs && up > 1 && up < 2.8) { runs = true; Shot("wesen_6_steinbock_springt"); }
                if (!seen && up > 2.9) { seen = true; Shot("wesen_7_steinbock_oben"); }
                return seen && t > 6;
            });
            if (!seen) Fail("der Steinbock klettert nicht hinauf");
            server.FillForTest(new BlockPos(foot.X - 5, foot.Y, foot.Z), new BlockPos(foot.X, foot.Y + 2, foot.Z + 16), BlockIds.Air);

            // 6. Im Herbst prallen zwei Dickhornwidder zusammen; die Schonzeit ist dann vorbei, und ein Wolf vertriebe sie
            server.KeepPredatorsAwayForTest = true;
            double year = 9 * GameCalendar.MonthsPerYear, now = server.TotalDays % year;
            server.PassDaysForTest(Math.Floor((0.83 * year - now + year) % year));
            server.SetTimeOfDayForTest(12);
            var rams = await Put(Breeds.Bighorn, 94, EntityKind.Sheep, (Livestock.Male, 11, -3), (Livestock.Male, 11, 3));
            int before = server.ClashesForTest, clash = 0;
            await Observe("Dickhornwidder", rams[0], 40, 0.8, (t, act, far) =>
            {
                double gap = Of(rams[0]) is { } a && Of(rams[1]) is { } b ? (a.Position - b.Position).Length : 99;
                int hits = server.ClashesForTest - before;
                if (clash == 0 && gap > 6.5) { clash = 1; Shot("wesen_8_widder_nehmen_anlauf"); }
                if (clash == 1 && gap < 2.3) { clash = 2; Shot("wesen_9_widder_prallen_zusammen"); }
                return hits >= 2;
            });
            if (server.ClashesForTest == before || clash < 2) Fail("die Widder prallen nicht zusammen");

            // 7. Das Lexikon hat je Tierart eine Seite mit den Rassen
            foreach (string page in new[] { "guide:tiere", "guide:baeren", "guide:woelfe", "guide:hirsche", "guide:wildschweine", "guide:schafe", "guide:ziegen", "guide:rinder", "guide:hasen" })
            {
                s.OpenLexicon(page);
                await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == page, 3, $"Lexikon: {page}");
                await Seconds(0.4);
                if (s.LexiconScreen.Overflow() is { } problem) Fail($"Lexikon, {page}: {problem}");
                Shot($"wesen_lexikon_{page[6..]}");
                s.CloseLexicon();
            }
        }
        finally
        {
            await Clean();
            server.KeepPredatorsAwayForTest = true;
        }
    }
}
