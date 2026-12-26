using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Echte Tiere und Monster vom Server: Sie drohen, laufen, beißen, sterben und rufen, und der Ausgang wird dabei aufgenommen. Das deckt den Weg vom
/// Fuß der gezeichneten Figur (<see cref="EntityRenderer.Stepped"/>) bis zum Lautsprecher.
/// </summary>
public partial class Probe
{
    /// <summary>
    /// Nimmt auf, was die Tiere einer Art hier tun. Jeder verlangte Klang muss kommen, und zwar dort, wo eines von ihnen gerade ist (oder bei
    /// <paramref name="place"/>). <paramref name="most"/>: lauter darf es über längere Zeit nicht sein (LUFS).
    /// </summary>
    private async Task Beasts(GameSession s, string what, EntityKind kind, Sound[] wanted, double seconds, double most, Action<double>? each = null)
    {
        Feed();
        var begin = wanted.Select(x => Heard(s, x)).ToArray();
        var seen = (int[])begin.Clone();
        var off = new double[wanted.Length];
        var last = new Dictionary<int, Vec3d>();
        var way = new List<(double T, Vec3d A, Vec3d B)>(); // wo sie in der letzten Sekunde entlangkamen: Die Figur gleitet der Stelle vom Server nach, und mancher ist schon tot
        var open = new List<(int I, Vec3d At, double Until, double Best)>(); // der erste Laut kommt oft an, bevor das Spiel das Tier kennt
        var from = DateTime.UtcNow;
        var record = Record(seconds);
        while (!record.IsCompleted)
        {
            double t = (DateTime.UtcNow - from).TotalSeconds;
            way.RemoveAll(w => w.T < t - 1);
            foreach (var e in s.Client.Entities.Values)
            {
                if (e.Kind != kind) continue;
                way.Add((t, last.GetValueOrDefault(e.Id, e.Position), e.Position));
                last[e.Id] = e.Position;
            }
            Settle(t);
            each?.Invoke(t);
            await Frame();
            for (int i = 0; i < wanted.Length; i++)
            {
                if (Heard(s, wanted[i]) == seen[i]) continue;
                seen[i] = Heard(s, wanted[i]);
                open.Add((i, s.Audio.PlayedAt.GetValueOrDefault(wanted[i]) ?? default, t + 0.7, 99));
            }
        }
        Settle(double.PositiveInfinity);
        void Settle(double t)
        {
            for (int k = open.Count - 1; k >= 0; k--)
            {
                var o = open[k];
                foreach (var w in way) o.Best = Math.Min(o.Best, Beside(o.At, w.A, w.B));
                open[k] = o;
                if (t < o.Until && o.Best > 0.5) continue;
                off[o.I] = Math.Max(off[o.I], o.Best);
                open.RemoveAt(k);
            }
        }
        static double Beside(Vec3d p, Vec3d a, Vec3d b)
        {
            var ab = b - a;
            double long2 = ab.X * ab.X + ab.Y * ab.Y + ab.Z * ab.Z, along = long2 < 1e-9 ? 0 : Math.Clamp(((p.X - a.X) * ab.X + (p.Y - a.Y) * ab.Y + (p.Z - a.Z) * ab.Z) / long2, 0, 1);
            return (p - (a + ab * along)).Length;
        }
        var (x, rate) = await record;
        double whole = Loudness.Of(x, rate, 2), lasting = Loudness.Lasting(x, rate, 2), peak = Loudness.ToDb(x.Max(Math.Abs));
        Note($"{what,-26} {string.Join(", ", wanted.Select((w, i) => $"{w} {seen[i] - begin[i]}-mal, höchstens {off[i]:0.0} Blöcke daneben"))}; "
            + $"{whole:0.0} LUFS, laute Stellen {lasting:0.0} (höchstens {most:0}), Spitze {peak:0.0} dBFS");
        for (int i = 0; i < wanted.Length; i++)
        {
            if (seen[i] == begin[i]) Fail($"{what}: {wanted[i]} kam nicht");
            else if (off[i] > 3) Fail($"{what}: {wanted[i]} kam {off[i]:0.0} Blöcke neben dem Tier");
        }
        if (whole < -55) Fail($"{what}: nichts zu hören ({whole:0.0} LUFS)");
        if (lasting > most) Fail($"{what}: zu laut ({lasting:0.0} LUFS, höchstens {most:0})");
        if (peak > -0.5) Fail($"{what}: übersteuert ({peak:0.0} dBFS)");
        await Seconds(0.3);
    }

    private async Task SoundBeasts(GameSession s)
    {
        var server = s.Server!;
        bool keptAway = server.KeepPredatorsAwayForTest;
        s.SetInventoryOpen(false);
        var feet = await BuildingSite(s);
        // ein Gehege, damit keines wegläuft: 24 × 21 Blöcke, der Spieler steht etwas rechts der Mitte
        var pen = new List<(BlockPos, ushort)>();
        for (int a = -15; a <= 10; a++)
        for (int b = -11; b <= 11; b++)
        {
            pen.Add((feet.Offset(a, -1, b), Soil.Grass(2)));
            if (a is -15 or 10 || b is -11 or 11)
                for (int y = 0; y <= 2; y++) pen.Add((feet.Offset(a, y, b), BlockIds.Granite));
        }
        server.SetBlocks([.. pen]);
        var stand = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        Vec3d At(double ahead, double side) => stand + new Vec3d(-ahead, 0, side); // Blick nach −X
        double healed = 0;
        // bleibt stehen, sieht nach vorn und wird wieder gesund: Ein Rückstoß trüge ihn sonst davon
        void Stay(double t)
        {
            s.Player.Body.Position = stand;
            s.Player.Body.Yaw = Math.PI / 2;
            s.Player.Body.Pitch = -0.25;
            if (t < healed) healed = 0;
            if (t - healed < 0.8) return;
            healed = t;
            server.SetHealthForTest("Probe", 15);
        }
        async Task Clear()
        {
            server.RemoveCreaturesNearForTest(stand, 60);
            await Seconds(0.5);
        }
        // Wetter und Wasser schweigen; die Tiere melden sich wie im Spiel
        var quiet = s.Listening.Where(n => n is not (Audio.Hearing or Audio.Ambient or Audio.Creatures)).ToArray();
        foreach (var node in quiet) node.ProcessMode = ProcessModeEnum.Disabled;
        foreach (var bed in Enum.GetValues<Sound>().Where(b => s.Audio.BedLevel(b) > 0)) s.Audio.SetBed(bed, 0);
        try
        {
            FullVolume();
            s.Client.SelectSlot(8);
            server.KeepPredatorsAwayForTest = false;
            server.SetHealthForTest("Probe", 15);
            Stay(0);
            await Clear();
            await Seconds(2);

            // Eine Herde Hirschkühe steht vor ihm; eine bekommt einen Schlag, alle laufen davon
            var herd = new List<int>();
            for (int i = 0; i < 6; i++) herd.Add(server.SpawnAnimalForTest(EntityKind.Deer, Livestock.Female, At(2.5 + i / 3 * 1.5, i % 3 * 1.6 - 1.6), herd: 4711));
            await Until(() => herd.All(s.Client.Entities.ContainsKey), 4, "die Herde");
            await Seconds(0.6);
            server.MoveAnimalForTest(herd[1], At(1.8, 0));
            await Seconds(0.2);
            s.Client.Attack(herd[1]);
            await Beasts(s, "Herde flieht", EntityKind.Deer, [Sound.HoofStep], 4, -24, Stay);
            Shot("klang_tiere_herde");
            await Clear();

            // Rinder streifen umher: selten ein schwerer Tritt, kein Getrommel
            for (int i = 0; i < 6; i++) server.SpawnAnimalForTest(EntityKind.Cattle, Livestock.Female, At(4 + i / 3 * 2.5, i % 3 * 2.5 - 2.5), herd: 4712);
            await Beasts(s, "Rinder streifen", EntityKind.Cattle, [Sound.HeavyStep], 16, -24, Stay);
            await Clear();

            // Wolf und Bär: Sie bemerken ihn, drohen, kommen gelaufen und schlagen zu
            foreach (var (kind, away, sounds, what) in new[]
            {
                (EntityKind.Wolf, 6.0, new[] { Sound.WolfGrowl, Sound.PawStep, Sound.WolfBite }, "Wolf greift an"),
                (EntityKind.Bear, 4.4, new[] { Sound.BearGrowl, Sound.HeavyStep, Sound.BearSwipe }, "Bär greift an"),
            })
            {
                int foe = server.SpawnWildForTest(kind, At(away, 0));
                server.SetFedForTest(foe, 0.1); // satt droht der Bär nur und täuscht an
                bool back = false;
                await Beasts(s, what, kind, sounds, 7, -16, t =>
                {
                    Stay(t);
                    if (back || t < 3) return;
                    back = true;
                    server.MoveAnimalForTest(foe, At(11, 0)); // noch einmal Anlauf: Er hat ihn im Blick und läuft
                });
                Shot("klang_tiere_" + kind.ToString().ToLowerInvariant());
                await Clear();
            }

            // Getroffen klagen sie mit eigener Stimme
            foreach (var (kind, variant, sound, what) in new[]
            {
                (EntityKind.Wolf, Livestock.Female, Sound.WolfHurt, "Wolf getroffen"), (EntityKind.Pig, Livestock.Female, Sound.PigHurt, "Sau getroffen"),
                (EntityKind.Sheep, Livestock.Female, Sound.SheepHurt, "Schaf getroffen"), (EntityKind.Chicken, Chickens.Hen, Sound.ChickenHurt, "Henne getroffen"),
            })
            {
                int it = kind == EntityKind.Chicken ? server.SpawnChickenForTest(At(2, 0), variant) : server.SpawnAnimalForTest(kind, variant, At(2, 0));
                await Until(() => s.Client.Entities.ContainsKey(it), 4, what);
                bool struck = false;
                int claps = Heard(s, Sound.Hit), others = Heard(s, Sound.HitBlade, Sound.HitBlunt), cried = Heard(s, sound);
                await Beasts(s, what, kind, [sound], 2.5, -16, t =>
                {
                    Stay(t);
                    if (struck || t < 0.4) return;
                    struck = true;
                    server.MoveAnimalForTest(it, At(1.8, 0));
                    s.Client.Attack(it);
                });
                (claps, others, cried) = (Heard(s, Sound.Hit) - claps, Heard(s, Sound.HitBlade, Sound.HitBlunt) - others, Heard(s, sound) - cried);
                if (claps != 1 || others != 0 || cried > 1) Fail($"{what}: ein Fausthieb klingt {claps}-mal nach Faust, {others}-mal nach Waffe, {cried} Klagen");
                await Clear();
            }

            // Der letzte Treffer: Man hört nur noch das Ende, nicht zugleich die Klage
            await HandTo(s, 0, new ItemStack(Metals.Tool(Metal.Iron, MetalTool.Sword), 1));
            foreach (var (kind, cry, end, what) in new[] { (EntityKind.Wolf, Sound.WolfHurt, Sound.WolfDie, "Wolf stirbt"), (EntityKind.Bear, Sound.BearGrowl, Sound.BearDie, "Bär stirbt") })
            {
                int foe = server.SpawnWildForTest(kind, At(3, 0));
                // Schwer verletzt läuft er davon, und die Figur bleibt stehen: Er kommt zurück vor das Schwert
                void Strike()
                {
                    if (s.Client.Entities.TryGetValue(foe, out var it) && (it.Position - stand).Length > 3) server.MoveAnimalForTest(foe, At(1.8, 0));
                    s.Client.Attack(foe);
                }
                // Der Bär hält elf Hiebe aus: die ersten fallen vor der Aufnahme
                var from = DateTime.UtcNow;
                await Until(() =>
                {
                    Stay((DateTime.UtcNow - from).TotalSeconds);
                    Strike();
                    return server.BeastForTest(foe) is { Health: < 30 };
                }, 6, what);
                int cries = Heard(s, cry), ends = Heard(s, end), fists = Heard(s, Sound.Hit);
                double cried = -9, ended = -9;
                await Beasts(s, what, kind, [end], 9, -14, t =>
                {
                    Stay(t);
                    if (Heard(s, cry) != cries) (cries, cried) = (Heard(s, cry), t);
                    if (Heard(s, end) != ends) (ends, ended) = (Heard(s, end), t);
                    Strike();
                });
                Note($"{what}: letzte Klage {ended - cried:0.00} s vor dem Ende");
                if (Heard(s, Sound.Hit) != fists) Fail($"{what}: das Schwert klingt auch noch nach der Faust");
                if (Math.Abs(ended - cried) < 0.3) Fail($"{what}: Klage und Ende klingen zugleich");
                await Clear();
            }
            server.ClearInventoryForTest("Probe");
            s.Client.SelectSlot(8);

            // Henne auf dem Nest, Küken und Hähne am frühen Morgen
            server.SetTimeOfDayForTest(6);
            await Until(() => s.Client.Calendar.HourOfDay is > 5.9 and < 6.5, 4, "sechs Uhr");
            var box = feet.Offset(-3, 0, 2);
            server.SetBlocks((box, BlockIds.Henbox));
            await Until(() => s.Client.World.GetBlock(box) == BlockIds.Henbox, 4, "Nest");
            int hen = server.SpawnChickenForTest(box.Center + new Vec3d(-1.2, -0.5, 0), Chickens.Hen);
            server.SetChickenForTest(hen, portions: 4, layInHours: 0);
            await Beasts(s, "Henne auf dem Nest", EntityKind.Chicken, [Sound.ChickRoost], 12, -22, Stay);
            await Clear();
            server.SetBlocks((box, BlockIds.Air));
            for (int i = 0; i < 3; i++)
            {
                server.SpawnChickenForTest(At(4, i * 2 - 2), Chickens.Rooster);
                server.SpawnChickenForTest(At(2.5, i * 1.2 - 1.2), Chickens.Chick, generation: 1);
            }
            await Beasts(s, "Küken und Hähne um sechs", EntityKind.Chicken, [Sound.ChickPeep, Sound.RoosterCrow], 28, -18, Stay);
            await Clear();

            // Bienenstich
            server.SetTimeOfDayForTest(12);
            var hive = feet.Offset(-2, 0, 0);
            server.SetBlocks((hive, Hives.MagazineHive(0, open: true)));
            await Until(() => s.Client.World.GetBlock(hive) == Hives.MagazineHive(0, open: true), 4, "Beute");
            server.SetHiveForTest(hive, 15_000, [Selfcraft.Core.Items.Frames.Full, Selfcraft.Core.Items.Frames.Full, Selfcraft.Core.Items.Frames.Full]);
            server.SetHealthForTest("Probe", 15);
            var chance = server.HiveStingForTest;
            server.HiveStingForTest = 1;
            await Deed(s, "Bienenstich", Sound.BeeSting, stand + new Vec3d(0, 1.3, 0), () => { s.Client.UseBlock(hive, false, new PlaceSpot(1, 1, 0)); return Task.CompletedTask; });
            server.HiveStingForTest = chance;
            server.SetBlocks((hive, BlockIds.Air));

            // Harpune: Die Leine strafft sich am Tier
            server.SetSlotForTest("Probe", 5, new ItemStack(ItemIds.Harpoon, 1));
            await HandTo(s, 0, new ItemStack(ItemIds.AirHarpoon, 1));
            var place = At(6, 0);
            LookFrom(s, stand, place + new Vec3d(0, 1, 0));
            RightMouse(true);
            await Seconds(2);
            RightMouse(false);
            await Until(() => Hunting.Loaded(s.Client.Inventory[0]).Count == 1, 4, "die Harpune ist geladen");
            int deer = server.SpawnAnimalForTest(EntityKind.Deer, Livestock.Male, place);
            await Until(() => s.Client.Entities.ContainsKey(deer), 3, "Hirsch");
            await Seconds(0.6);
            await Deed(s, "Harpune trifft Hirsch", Sound.SnareSnap, place, async () =>
            {
                server.MoveAnimalForTest(deer, place);
                LookFrom(s, stand, place + new Vec3d(0, 1, 0));
                await Seconds(0.15);
                RightMouse(true);
                await Seconds(0.05);
                RightMouse(false);
                for (int k = 0; k < 30 && server.HookedForTest().Length == 0; k++)
                {
                    server.MoveAnimalForTest(deer, place);
                    await Seconds(0.03);
                }
            }, 2.5);
            await Clear();
            server.ClearInventoryForTest("Probe");

            // Nachts: ein Schlickgänger schlägt zu und wird erschlagen
            server.SetTimeOfDayForTest(0);
            await Until(() => s.Client.Calendar.HourOfDay is < 1 or > 23.5, 4, "Mitternacht");
            await Clear();
            int mud = server.SpawnWildForTest(EntityKind.Mudwalker, At(5, 0));
            await Beasts(s, "Schlickgänger greift an", EntityKind.Mudwalker, [Sound.MonsterStrike], 7, -16, Stay);
            await HandTo(s, 0, new ItemStack(Metals.Tool(Metal.Iron, MetalTool.Sword), 1));
            await Beasts(s, "Schlickgänger stirbt", EntityKind.Mudwalker, [Sound.MonsterDie], 7, -14, t =>
            {
                Stay(t);
                s.Client.Attack(mud);
            });
        }
        finally
        {
            RightMouse(false);
            foreach (var node in quiet) node.ProcessMode = ProcessModeEnum.Inherit;
            server.KeepPredatorsAwayForTest = keptAway;
            server.RemoveCreaturesNearForTest(stand, 60);
            server.SetTimeOfDayForTest(11);
            server.ClearInventoryForTest("Probe");
            s.Client.SendChat("/heilen");
            Home(s, stand);
        }
        await Seconds(3);
    }
}
