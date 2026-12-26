using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Tiere aus der Nähe: jede Art mit ihren Varianten auf einer Wiese, stehend, fressend, im Schritt und im Galopp, dazu Kadaver, Fackellicht
/// bei Nacht, eine Herde in der Ferne und die Bildzeit mit vielen Tieren; die beiden Monster ebenso. Die Tiere und Monster stellt der Probelauf
/// nur ins Bild, der Server kennt sie nicht: So stehen sie still und lassen sich führen.
/// </summary>
public partial class Probe
{
    private int _dummy = -1000;

    private enum MeadowPart { Portraits, Acts, Monsters, Newcomers }

    private Task AnimalGallery(GameSession s) => OnTheMeadow(s, MeadowPart.Portraits);

    /// <summary>Angriff jeder Art, Umfallen beim Tod, dazu ein echter Wolf, der zubeißt und erlegt wird.</summary>
    private Task AnimalActs(GameSession s) => OnTheMeadow(s, MeadowPart.Acts);

    /// <summary>Schlickgänger und Klüftling: Gestalt, Gang, Angriff, Treffer, Zerfließen und Zerfallen, Augen im Dunkeln, dazu je ein echtes Monster.</summary>
    private Task MonsterActs(GameSession s) => OnTheMeadow(s, MeadowPart.Monsters);

    private Task NewMonsters(GameSession s) => OnTheMeadow(s, MeadowPart.Newcomers);

    private async Task OnTheMeadow(GameSession s, MeadowPart part)
    {
        var server = s.Server!;
        s.Client.SendChat("/zeit 10");
        s.Client.SendChat("/wetter klar");
        var feet = s.Player.WorldPosition.ToBlockPos();
        var home = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);

        // Wiese von 44 × 27 Blöcken; die Kamera steht am Rand und sieht nach −X, für kleine Tiere in einer Grube
        var stage = new List<(BlockPos, ushort)>();
        for (int a = -46; a <= -3; a++)
        for (int sd = -38; sd <= -12; sd++)
        {
            stage.Add((At(a, sd, -1), Soil.Grass(2)));
            for (int up = 0; up <= 7; up++) stage.Add((At(a, sd, up), BlockIds.Air));
        }
        server.SetBlocks([.. stage]);
        await Until(() => s.Client.World.GetBlock(At(-46, -12, -1)) == Soil.Grass(2), 8, "Wiese für die Tiere");
        var stand = At(-6, -25);
        server.SetBlocks([(stand.Offset(0, -1, 0), BlockIds.Air), (stand.Offset(0, -2, 0), BlockIds.Granite)]);
        s.Player.Body.Position = home + (stand.Center - home) * 0.5 + new Vec3d(0, 3, 0);
        await Seconds(0.3);
        s.Player.Body.Position = new Vec3d(stand.X + 0.5, stand.Y - 1, stand.Z + 0.5);
        server.RemoveCreaturesNearForTest(At(-24, -25).Center, 30);
        await Seconds(1.5);

        double ground = feet.Y;
        var shown = new List<int>();
        int Put(EntityKind kind, byte variant, double away, double side, double yaw, bool graze = false, int count = 60)
        {
            // Kennungen so wählen, dass das Tier in den nächsten Sekunden frisst oder eben nicht
            for (int tries = 0; tries < 4000; tries++)
            {
                _dummy--;
                float now = AnimalMotion.GrazeAt(s.Entities.Time + 0.6, _dummy), soon = AnimalMotion.GrazeAt(s.Entities.Time + 2.6, _dummy);
                if (graze ? now >= 1 && soon >= 1 : now <= 0 && soon <= 0) break;
            }
            var pos = new Vec3d(stand.X + 0.5 - away, ground, stand.Z + 0.5 + side);
            var e = new ClientEntity(_dummy, kind, pos, (float)yaw, variant, count);
            s.Client.Entities[e.Id] = e;
            s.Entities.Add(e);
            shown.Add(e.Id);
            return e.Id;
        }
        int Dead(EntityKind kind, byte variant, double away, double side, double yaw, bool butchered)
        {
            int id = Put(EntityKind.Carcass, 0, away, side, yaw);
            s.Entities.Remove(id);
            var e = new ClientEntity(id, EntityKind.Carcass, s.Client.Entities[id].Position, (float)yaw, (ushort)kind, Remains.Pack(0.7, butchered, variant));
            s.Client.Entities[id] = e;
            s.Entities.Add(e);
            return id;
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
        async Task Look(double height, double away, double side = 0)
        {
            var eye = s.Player.Body.Eye;
            double dx = -away, dy = ground + height - eye.Y;
            s.Player.Body.Yaw = Math.Atan2(-dx, -side);
            s.Player.Body.Pitch = Math.Asin(dy / Math.Sqrt(dx * dx + dy * dy + side * side));
            await Seconds(0.7);
        }
        async Task Raise(bool up)
        {
            server.SetBlocks([(stand.Offset(0, -1, 0), up ? BlockIds.Granite : BlockIds.Air)]);
            await Until(() => s.Client.World.GetBlock(stand.Offset(0, -1, 0)) == (up ? BlockIds.Granite : BlockIds.Air), 3, "Standplatz");
            s.Player.Body.Position = new Vec3d(stand.X + 0.5, stand.Y - (up ? 0 : 1), stand.Z + 0.5);
            await Seconds(0.2);
        }

        // Blickrichtung der Tiere: 0 sieht nach −Z (im Bild nach rechts), −π/2 zur Kamera
        const double Right = 0, Left = Math.PI, Camera = -Math.PI / 2;
        async Task Family(EntityKind kind, string name, double away, double gap, double height, params byte[] variants)
        {
            // zwei Reihen: vorn schräg zur Kamera, dahinter von der Seite und fressend
            for (int i = 0; i < variants.Length; i++)
                Put(kind, variants[i], away, (i - (variants.Length - 1) / 2.0) * gap, i % 2 == 0 ? Camera + 0.75 : Camera - 0.75);
            await Look(height, away);
            Shot($"tier_{name}");
            Clear();
            for (int i = 0; i < variants.Length; i++)
                Put(kind, variants[i], away, (i - (variants.Length - 1) / 2.0) * gap, i % 2 == 0 ? Right : Left, graze: i != 1);
            await Look(height * 0.9, away);
            Shot($"tier_{name}_seite");
            Clear();
        }
        // Alle laufen im Tempo ihrer Art quer durchs Bild, drei Fotos kurz nacheinander
        async Task March((EntityKind Kind, byte Variant, double Away, double From)[] line, Func<EntityKind, double> speed, string name, double height, double away)
        {
            foreach (var x in line) Put(x.Kind, x.Variant, x.Away, x.From + speed(x.Kind) * 1.6, Right);
            await Look(height, away);
            var ids = shown.ToList();
            var from = ids.Select(id => s.Client.Entities[id].Position).ToList();
            var start = DateTime.UtcNow;
            for (int shot = 0; shot < 3;)
            {
                await Frame();
                double t = (DateTime.UtcNow - start).TotalSeconds;
                for (int i = 0; i < ids.Count; i++) s.Client.Entities[ids[i]].Position = from[i] with { Z = from[i].Z - speed(line[i].Kind) * t };
                if (t < 1.35 + shot * 0.13) continue;
                shot++;
                Shot($"{name}_{shot}");
            }
            Clear();
        }
        async Task Portraits()
        {
            byte[] herd = [Livestock.Female, Livestock.Male, Livestock.Baby];
            await Raise(true);
            await Family(EntityKind.Deer, "hirsch", 3.6, 1.7, 0.9, herd);
            await Raise(false);
            await Family(EntityKind.Pig, "wildschwein", 3.0, 1.5, 0.5, herd);
            await Family(EntityKind.Sheep, "wildschaf", 3.0, 1.5, 0.6, herd);
            await Family(EntityKind.Goat, "ziege", 2.8, 1.3, 0.6, herd);
            await Family(EntityKind.Wolf, "wolf", 2.9, 1.4, 0.55, herd);
            await Family(EntityKind.Bear, "baer", 4.2, 2.4, 0.8, herd); // die anderen Bären: Probe.Beasts.cs
            await Family(EntityKind.Hare, "hase", 1.5, 0.6, 0.22, 0, 0, 0);
            await Family(EntityKind.Chicken, "huhn", 1.9, 0.62, 0.28, Chickens.Hen, Chickens.Rooster, Chickens.Chick, Chickens.HenPoult, Chickens.RoosterPoult);

            // Gesichter: ganz nah
            await Raise(true);
            Put(EntityKind.Deer, Livestock.Male, 1.7, 0.1, Camera + 0.5);
            await Look(1.35, 1.7);
            Shot("tier_kopf_hirsch");
            Clear();
            await Raise(false);
            foreach (var (kind, name, away, height) in new[]
                     {
                         (EntityKind.Pig, "wildschwein", 1.7, 0.62), (EntityKind.Sheep, "wildschaf", 1.5, 0.95), (EntityKind.Goat, "ziege", 1.4, 0.95), (EntityKind.Wolf, "wolf", 1.5, 0.75),
                         (EntityKind.Bear, "baer", 2.4, 1.05),
                     })
            {
                Put(kind, Livestock.Male, away, 0, Camera + 0.5);
                await Look(height, away);
                Shot($"tier_kopf_{name}");
                Clear();
            }

            // Schritt und Galopp: alle Arten laufen quer durchs Bild
            await Raise(true);
            (EntityKind, byte, double, double)[] line =
            [
                (EntityKind.Bear, 0, 10, 4), (EntityKind.Deer, Livestock.Male, 9.4, 0), (EntityKind.Deer, Livestock.Female, 8.2, -3.4), (EntityKind.Wolf, Livestock.Male, 7, 2.5),
                (EntityKind.Pig, Livestock.Male, 7.4, -0.6), (EntityKind.Sheep, Livestock.Male, 5.9, -2.6), (EntityKind.Goat, Livestock.Female, 5.6, 0.4), (EntityKind.Hare, 0, 4.2, 1.6), (EntityKind.Chicken, Chickens.Hen, 3.9, -0.8),
            ];
            await March(line, _ => 1.6, "tier_schritt", 0.5, 6.6);
            await March(line, _ => 6, "tier_galopp", 0.5, 6.6);

            // Kadaver, einer davon ausgenommen
            Dead(EntityKind.Deer, Livestock.Male, 4.6, -1.4, Right, false);
            Dead(EntityKind.Deer, Livestock.Female, 4.8, 1.6, Right, true);
            Dead(EntityKind.Pig, Livestock.Male, 3, -1, Left, false);
            Dead(EntityKind.Hare, 0, 2.4, 0.2, Right, false);
            Dead(EntityKind.Chicken, Chickens.Rooster, 2.5, 1.1, Right, false);
            await Look(0.1, 3.6);
            Shot("tier_kadaver");
            Clear();

            // Herde in der Ferne und Bildzeit mit vielen Tieren
            foreach (var (away, side, variant, yaw, graze) in new[]
                     {
                         (24.0, -5.0, Livestock.Female, Right, true), (26, -1, Livestock.Male, Right, false), (28, 3, Livestock.Female, Left, true), (30, -3, Livestock.Baby, Right, false), (33, 1, Livestock.Female, Camera, false),
                         (36, 6, Livestock.Female, Left, true), (38, -6, Livestock.Female, Right, true),
                     })
                Put(EntityKind.Deer, (byte)variant, away, side, yaw, graze);
            await Look(0.8, 28);
            Shot("tier_ferne");
            Clear();
            double Median(List<double> ms) => ms.OrderBy(x => x).ElementAt(ms.Count / 2);
            async Task<double> FrameTime(int animals)
            {
                for (int i = 0; i < animals; i++) Put(i % 2 == 0 ? EntityKind.Deer : EntityKind.Pig, (byte)(i % 3), 6 + i / 8 * 2.2, (i % 8 - 3.5) * 2, i);
                await Seconds(1);
                var ms = new List<double>();
                var last = DateTime.UtcNow;
                while (ms.Count < 200)
                {
                    await Frame();
                    var now = DateTime.UtcNow;
                    ms.Add((now - last).TotalMilliseconds);
                    last = now;
                }
                Clear();
                return Median(ms);
            }
            double empty = await FrameTime(0), many = await FrameTime(60);
            Note($"Bildzeit: ohne Tiere {empty:0.00} ms, mit 60 Tieren {many:0.00} ms");

            // Nacht mit einer Fackel
            s.Client.SendChat("/zeit 0");
            server.SetBlocks([(At(-9, -23), BlockIds.Torch)]);
            Put(EntityKind.Wolf, Livestock.Male, 4.2, 0.3, Camera + 0.7);
            Put(EntityKind.Pig, Livestock.Female, 4.4, 2.6, Camera - 0.6);
            Put(EntityKind.Deer, Livestock.Female, 8, -2, Right);
            await Seconds(1.5);
            await Look(0.6, 4.2, 0.8);
            Shot("tier_nacht");
            Clear();
            s.Client.SendChat("/zeit 10");
        }

        // Wartet bis zu diesem Augenblick nach dem Beginn und macht das Foto; ein Foto hält das Spiel kurz an, deshalb je Augenblick ein neuer Durchgang
        async Task ShotAfter(double t, Action start, string name)
        {
            var from = DateTime.UtcNow;
            start();
            while ((DateTime.UtcNow - from).TotalSeconds < t) await Frame();
            Shot(name);
        }
        const double Side = Right - 0.45; // von der Seite, leicht zur Kamera
        void Face(Vec3d at, double height)
        {
            var d = at + new Vec3d(0, height, 0) - s.Player.Body.Eye;
            s.Player.Body.Yaw = Math.Atan2(-d.X, -d.Z);
            s.Player.Body.Pitch = Math.Asin(d.Y / d.Length);
        }

        // Ein echtes Wesen vom Server greift an: Es holt aus, trifft und wird erlegt. Liefert die Stelle, an der es fiel
        async Task<Vec3d> Fight(EntityKind kind, string command, string shot)
        {
            server.KeepPredatorsAwayForTest = false;
            bool Sword(ItemStack x) => !x.IsEmpty && ItemRegistry.Get(x.Id).Key == "steel_sword";
            if (!s.Client.Inventory.Snapshot().Any(Sword)) s.Client.SendChat("/gib steel_sword");
            await Until(() => s.Client.Inventory.Snapshot().Any(Sword), 4, "Schwert");
            s.Client.SelectSlot(Array.FindIndex(s.Client.Inventory.Snapshot(), Sword));
            s.Client.SendChat("/heilen");
            await Seconds(0.3);
            int strikes = s.Entities.StrikeCount;
            double health = s.Client.Stats!.Health, middle = Creatures.Get(kind).Height * 0.7;
            var known = s.Client.Entities.Keys.ToHashSet();
            bool New(ClientEntity e) => e.Kind == kind && !known.Contains(e.Id);
            s.Client.SendChat(command);
            await Until(() => s.Client.Entities.Values.Any(New), 5, $"ein echtes Wesen: {kind}");
            // nachts kann in der Ferne zugleich ein anderes erscheinen
            int foe = s.Client.Entities.Values.Where(New).MinBy(e => (e.Position - s.Player.WorldPosition).Length)!.Id;
            if (kind == EntityKind.Wolf) server.SetFedForTest(foe, 0.1); // der Befehl würfelt den Hunger, und ein satter Wolf greift nicht an
            await Until(() =>
            {
                if (s.Client.Entities.TryGetValue(foe, out var w)) Face(w.Position, middle);
                return s.Entities.StrikeCount > strikes;
            }, 15, $"{kind} holt aus");
            await Seconds(0.12);
            Shot(shot); // der Hieb trifft nach 0,4 bis 0,5 s
            await Until(() => s.Client.Stats!.Health < health - 0.3, 6, $"{kind} trifft");
            var last = s.Client.Entities.TryGetValue(foe, out var near) ? near.Position : Vec3d.Zero;
            await Until(() =>
            {
                if (!s.Client.Entities.TryGetValue(foe, out var w)) return true;
                Face(last = w.Position, middle);
                s.Client.Attack(foe);
                return false;
            }, 25, $"{kind} ist erlegt");
            Note($"{kind} vom Server holte {s.Entities.StrikeCount - strikes} Mal aus");
            return last;
        }
        async Task Acts()
        {
            await Raise(false);
            (EntityKind Kind, byte Variant, double Away, double Side)[][] groups =
            [
                [(EntityKind.Wolf, Livestock.Male, 3.4, -1.9), (EntityKind.Goat, Livestock.Male, 3.3, 0.1), (EntityKind.Pig, Livestock.Male, 3.4, 2.0)],
                [(EntityKind.Bear, 0, 4.6, -2.6), (EntityKind.Deer, Livestock.Male, 4.6, 0.3), (EntityKind.Sheep, Livestock.Male, 4.3, 2.6)],
            ];
            for (int g = 0; g < groups.Length; g++)
            {
                foreach (var x in groups[g]) Put(x.Kind, x.Variant, x.Away, x.Side, Side);
                await Look(0.6, 3.6);
                var ids = shown.ToList();
                foreach (var (t, name) in new[] { (0.13, "aus"), (0.27, "hieb"), (0.42, "nach") })
                {
                    await ShotAfter(t, () => ids.ForEach(s.Entities.Strike), $"tier_angriff_{g + 1}_{name}");
                    await Seconds(1.1);
                }
                await ShotAfter(0.1, () => ids.ForEach(s.Entities.Hurt), $"tier_getroffen_{g + 1}");
                await Seconds(0.5); // wer unter dem Treffer verschwindet, gilt als tot und fällt um
                Clear();
            }

            // Tod: Der Kadaver übernimmt das Umfallen; das Kitz hinterlässt keinen, fällt selbst und ist danach weg
            (EntityKind Kind, byte Variant, double Away, double Side)[] doomed =
            [
                (EntityKind.Deer, Livestock.Male, 5, -2.6), (EntityKind.Bear, 0, 5.4, 1), (EntityKind.Wolf, Livestock.Female, 3.3, -1.2),
                (EntityKind.Hare, 0, 2.4, 0.1), (EntityKind.Chicken, Chickens.Rooster, 2.5, 1.1), (EntityKind.Deer, Livestock.Baby, 3.4, 2.4),
            ];
            foreach (var (t, name) in new[] { (0.22, 1), (0.45, 2), (0.6, 3), (1.15, 4) })
            {
                foreach (var x in doomed) Put(x.Kind, x.Variant, x.Away, x.Side, Side);
                await Look(0.35, 3.6);
                var ids = shown.ToList();
                var dead = new List<int>();
                var kitz = Vec3d.Zero;
                await ShotAfter(t, () =>
                {
                    for (int i = 0; i < ids.Count; i++)
                    {
                        s.Entities.Hurt(ids[i]);
                        var at = s.Client.Entities[ids[i]].Position;
                        if (Livestock.IsYoungOf(doomed[i].Kind, doomed[i].Variant)) kitz = at;
                        s.Client.Entities.Remove(ids[i]);
                        s.Entities.Remove(ids[i]);
                        if (Livestock.IsYoungOf(doomed[i].Kind, doomed[i].Variant)) continue;
                        var e = new ClientEntity(--_dummy, EntityKind.Carcass, at, (float)Side, (ushort)doomed[i].Kind, Remains.Pack(0.7, false, doomed[i].Variant));
                        s.Client.Entities[e.Id] = e;
                        s.Entities.Add(e);
                        shown.Add(e.Id);
                        dead.Add(e.Id);
                    }
                    if (s.Entities.DyingCount != 1) Fail($"{s.Entities.DyingCount} Tiere fallen ohne Kadaver statt 1 (das Kitz)");
                    if (dead.Count(s.Entities.IsFalling) != 5) Fail($"{dead.Count(s.Entities.IsFalling)} Kadaver fallen statt 5");
                }, $"tier_tod_{name}");
                if (s.Entities.DyingPosition(0) is not { } lies || Math.Abs(lies.Y - kitz.Y) > 0.05) Fail("das tote Kitz liegt nicht am Boden");
                await Seconds(1.2);
                if (dead.Any(s.Entities.IsFalling)) Fail("ein Kadaver fällt nach über einer Sekunde noch");
                if (name == 4)
                {
                    await Until(() => s.Entities.DyingCount == 0, 3, "das tote Kitz verschwindet");
                    Shot("tier_tod_5");
                }
                Clear();
            }
            Dead(EntityKind.Deer, Livestock.Male, 4, 0, Right, false);
            if (s.Entities.IsFalling(shown[^1])) Fail("ein Kadaver, der schon lag, fällt um");
            Clear();
            await Until(() => s.Entities.DyingCount == 0, 4, "keine sterbenden Tiere übrig");

            // Ein echter Wolf vom Server: Er holt aus, beißt, wird erlegt und fällt
            await Raise(true);
            var last = await Fight(EntityKind.Wolf, "/tier wolf", "tier_echt_biss");
            await Until(() => s.Client.Entities.Values.Any(e => e.Kind == EntityKind.Carcass && (e.Position - last).Length < 6), 2, "sein Kadaver");
            var body = s.Client.Entities.Values.First(e => e.Kind == EntityKind.Carcass && (e.Position - last).Length < 6);
            if (!s.Entities.IsFalling(body.Id)) Fail("der echte Wolf fällt nicht um, der Kadaver liegt sofort da");
            await Seconds(0.35);
            Face(body.Position, 0.5);
            Shot("tier_echt_tod_1");
            await Seconds(1);
            Face(body.Position, 0.5);
            await Seconds(0.1);
            Shot("tier_echt_tod_2");
            server.RemoveCreatureForTest(body.Id);
            server.KeepPredatorsAwayForTest = true;
            s.Client.SendChat("/heilen");
        }
        async Task Monsters()
        {
            const EntityKind Mud = EntityKind.Mudwalker, Stone = EntityKind.Crawler;
            const double Back = Math.PI / 2;
            s.Entities.PainForTest = 0; // am Tag duckten sie sich sonst vor dem Licht
            int Slot(Func<ItemStack, bool> match) => Array.FindIndex(s.Client.Inventory.Snapshot(), 0, 9, x => match(x));
            int empty = Slot(x => x.IsEmpty);
            if (empty < 0) Fail("kein leeres Feld für die leere Hand");
            else s.Client.SelectSlot(empty);
            // Gestalt: schräg von vorn, von der Seite und von hinten, dann das Gesicht
            foreach (var (kind, name, up, away, gap, height, near, face) in new[] { (Mud, "schlick", true, 3.4, 1.5, 1.0, 1.35, 1.55), (Stone, "klueft", false, 2.5, 1.5, 0.35, 1.15, 0.35) })
            {
                await Raise(up);
                Put(kind, 0, away, -gap, Camera + 0.75);
                Put(kind, 0, away, 0, Camera);
                Put(kind, 0, away, gap, Camera - 0.75);
                await Look(height, away);
                Shot($"monster_{name}");
                Clear();
                Put(kind, 0, away, -gap, Right);
                Put(kind, 0, away, 0, Back + 0.4);
                Put(kind, 0, away, gap, Left);
                await Look(height * 0.9, away);
                Shot($"monster_{name}_seite");
                Clear();
                Put(kind, 0, near, 0, Camera + 0.45);
                await Look(face, near);
                Shot($"monster_kopf_{name}");
                Clear();
            }

            // Gang im Tempo der Art
            await Raise(true);
            (EntityKind, byte, double, double)[] line = [(Mud, 0, 5, 1.8), (Mud, 0, 5.4, -0.8), (Stone, 0, 3.6, 0.9), (Stone, 0, 3.8, -1.2)];
            await March(line, k => Creatures.Get(k).WalkSpeed, "monster_schritt", 0.7, 4.4);
            await March(line, k => Creatures.Get(k).RunSpeed, "monster_lauf", 0.7, 4.4);

            // Ausholen, Hieb, Nachschwung und Treffer
            (EntityKind Kind, double Away, double Side, double Yaw)[] pair = [(Mud, 3.8, -1.7, Side), (Mud, 3.9, 0.1, Camera + 0.35), (Stone, 2.9, 1.1, Camera + 0.35), (Stone, 3.1, 2.6, Side)];
            foreach (var x in pair) Put(x.Kind, 0, x.Away, x.Side, x.Yaw);
            await Look(0.8, 3.6);
            var ids = shown.ToList();
            foreach (var (t, name) in new[] { (0.13, "aus"), (0.27, "hieb"), (0.42, "nach") })
            {
                await ShotAfter(t, () => ids.ForEach(s.Entities.Strike), $"monster_angriff_{name}");
                await Seconds(1.1);
            }
            await ShotAfter(0.1, () => ids.ForEach(s.Entities.Hurt), "monster_getroffen");
            await Seconds(0.5);
            Clear();

            // Tod: kein Kadaver, der Schlickgänger zerfließt, der Klüftling zerfällt, Krümel fliegen, danach ist die Stelle leer
            (double T, int Name)[] moments = [(0.2, 1), (0.45, 2), (0.75, 3), (1.4, 4)];
            foreach (var (t, name) in moments)
            {
                Put(Mud, 0, 3.6, -1, Side);
                Put(Stone, 0, 3, 1, Side);
                await Look(0.5, 3.4);
                int crumbs = s.Particles.Sim.Count;
                await ShotAfter(t, () =>
                {
                    foreach (int id in shown)
                    {
                        s.Entities.Hurt(id);
                        s.Client.Entities.Remove(id);
                        s.Entities.Remove(id);
                    }
                    shown.Clear();
                    if (s.Entities.DyingCount != 2) Fail($"{s.Entities.DyingCount} Monster zerfallen statt 2");
                    if (s.Particles.Sim.Count < crumbs + 30) Fail($"nur {s.Particles.Sim.Count - crumbs} Krümel");
                }, $"monster_tod_{name}");
                for (int i = 0; i < s.Entities.DyingCount; i++)
                    if (Math.Abs(s.Entities.DyingPosition(i)!.Value.Y - ground) > 0.05) Fail("ein totes Monster liegt nicht am Boden");
                await Until(() => s.Entities.DyingCount == 0, 5, "die toten Monster verschwinden");
            }
            Shot("monster_tod_5");

            // Im Tageslicht schützen sie sich und rauchen. Der Schlickgänger zerfließt darin ohne Treffer; ein Klüftling, der nur verschwindet, ist einfach weg
            s.Entities.PainForTest = null;
            Put(Mud, 0, 3.4, -0.8, Side);
            Put(Stone, 0, 3, 1, Side);
            await Look(0.7, 3.4);
            await Until(() => shown.All(id => s.Entities.PainOf(id) > 0.9f), 3, "die Monster leiden im Tageslicht");
            await Seconds(2.5);
            Shot("monster_tageslicht_schutz");
            await ShotAfter(0.6, () =>
            {
                foreach (int id in shown)
                {
                    s.Client.Entities.Remove(id);
                    s.Entities.Remove(id);
                }
                shown.Clear();
                if (s.Entities.DyingCount != 1) Fail($"{s.Entities.DyingCount} Monster zerfließen ohne Treffer statt 1");
            }, "monster_tageslicht");
            await Until(() => s.Entities.DyingCount == 0, 5, "der Schlickgänger ist zerflossen");

            // Nacht: ohne Licht sieht man nur Augen und Umriss
            s.Client.SendChat("/zeit 0");
            await Until(() => s.Client.Calendar.Daylight < 0.2, 5, "Nacht");
            Put(Mud, 0, 4.2, -1.2, Camera + 0.3);
            Put(Stone, 0, 3.4, 1, Camera - 0.3);
            Put(Mud, 0, 14, 2.5, Camera);
            await Seconds(1.5);
            await Look(0.9, 4);
            if (shown.Any(id => s.Entities.PainOf(id) > 0.05f)) Fail("im Dunkeln leiden die Monster unter Licht");
            Shot("monster_nacht");

            // Eine Fackel daneben: Sie ducken sich, schützen die Augen und rauchen. Am Rand des Lichts stehen sie aufrecht
            var torch = At(-10, -25);
            server.SetBlocks([(torch, BlockIds.Torch)]);
            await Until(() => s.Client.World.GetBlock(torch) == BlockIds.Torch, 3, "Fackel");
            await Until(() => shown.Take(2).All(id => s.Entities.PainOf(id) > 0.7f), 4, "die Monster an der Fackel leiden");
            await Seconds(2.5);
            if (!s.Particles.Sim.Items.ToArray().Any(p => p.Kind == Core.Effects.ParticleKind.Dust)) Fail("im Licht steigt kein Rauch auf");
            Shot("monster_im_licht");
            Clear();
            Put(Mud, 0, 11.4, -1.4, Camera + 0.2);
            Put(Stone, 0, 10.8, 1, Camera - 0.2);
            Put(Mud, 0, 12.6, 3.2, Camera - 0.3);
            await Look(0.9, 7);
            await Seconds(1);
            if (shown.Any(id => s.Entities.PainOf(id) > 0.05f)) Fail("am Rand des Lichts leiden die Monster schon");
            Shot("monster_am_rand");
            Clear();
            server.SetBlocks([(torch, BlockIds.Air)]);

            // Auch die Fackel in der Hand hält sie ab
            bool Fire(ItemStack x) => x.Id == BlockIds.Torch;
            if (Slot(Fire) < 0) s.Client.SendChat("/gib fackel 1");
            await Until(() => Slot(Fire) >= 0, 4, "Fackel für die Hand");
            s.Client.SelectSlot(Slot(Fire));
            Put(Mud, 0, 3.4, -0.7, Camera + 0.2);
            Put(Stone, 0, 2.8, 0.9, Camera - 0.2);
            await Look(0.8, 3.4);
            await Until(() => shown.All(id => s.Entities.PainOf(id) > 0.9f), 3, "die Monster leiden im Schein der Fackel in der Hand");
            await Seconds(1);
            Shot("monster_fackel_hand");
            Clear();

            // Echte Monster vom Server greifen nur an, wer im Dunkeln steht: Nacht, Schwert in der Hand, eine Fackel erst weit an der Seite
            var glimmer = At(-6, -15);
            server.SetBlocks([(glimmer, BlockIds.Torch)]);
            foreach (var (kind, command, name) in new[] { (Mud, "/tier schlickgänger", "schlick"), (Stone, "/tier klüftling", "klueft") })
            {
                var last = await Fight(kind, command, $"monster_echt_{name}_schlag");
                if (s.Entities.DyingCount == 0) Fail($"{kind} vom Server ist einfach weg");
                await Seconds(0.45);
                Face(last, 0.3);
                await Frame();
                Shot($"monster_echt_{name}_tod");
                await Until(() => s.Entities.DyingCount == 0, 5, $"{kind} verschwindet");
            }
            server.KeepPredatorsAwayForTest = true;
            server.SetBlocks([(glimmer, BlockIds.Air)]);
            s.Client.SendChat("/heilen");
            s.Client.SendChat("/zeit 10");
            await Seconds(0.5);
        }

        // Dornspucker, Huscher, Erzrücken: Gestalt, Gang, Angriff, Tod, Nacht und Licht
        async Task Newcomers()
        {
            const EntityKind Thorny = EntityKind.Spitter, Small = EntityKind.Scurrier, Heavy = EntityKind.Hulk;
            s.Entities.PainForTest = 0; // am Tag duckten sie sich sonst vor dem Licht
            int empty = Array.FindIndex(s.Client.Inventory.Snapshot(), 0, 9, x => x.IsEmpty);
            if (empty < 0) Fail("kein leeres Feld für die leere Hand");
            else s.Client.SelectSlot(empty);
            foreach (var (kind, name, up, away, gap, height, near, face) in new[]
                     {
                         (Thorny, "dorn", true, 3.0, 1.6, 0.7, 1.5, 0.95), (Small, "huscher", false, 1.7, 0.95, 0.22, 0.95, 0.3), (Heavy, "erz", true, 4.8, 2.5, 0.8, 2.3, 0.6),
                     })
            {
                await Raise(up);
                Put(kind, 0, away, -gap, Camera + 0.75);
                Put(kind, 0, away, 0, Camera + 0.1);
                Put(kind, 0, away, gap, Camera - 0.75);
                await Look(height, away);
                Shot($"neu_{name}");
                Clear();
                Put(kind, 0, away, -gap, Right);
                Put(kind, 0, away, 0, Math.PI / 2 + 0.4);
                Put(kind, 0, away, gap, Left);
                await Look(height * 0.9, away);
                Shot($"neu_{name}_seite");
                Clear();
                Put(kind, 0, near, 0, Camera + 0.45);
                await Look(face, near);
                Shot($"neu_kopf_{name}");
                Clear();
            }

            // alle fünf nebeneinander: Größe und Umriss
            await Raise(true);
            void Everyone(double away)
            {
                Put(EntityKind.Mudwalker, 0, away, -2.9, Camera + 0.4);
                Put(Thorny, 0, away, -1.35, Camera + 0.35);
                Put(Small, 0, away - 0.8, -0.2, Camera + 0.3);
                Put(EntityKind.Crawler, 0, away - 0.6, 0.9, Camera - 0.3);
                Put(Heavy, 0, away + 0.3, 2.6, Camera - 0.4);
            }
            Everyone(4.6);
            await Look(0.8, 4.6);
            Shot("neu_alle");
            Clear();

            (EntityKind, byte, double, double)[] line = [(Heavy, 0, 6.2, 0.6), (Thorny, 0, 4.6, -1.2), (Small, 0, 3.0, 0.7), (Small, 0, 3.3, -0.6)];
            await March(line, k => Creatures.Get(k).WalkSpeed, "neu_schritt", 0.7, 4.6);
            await March(line, k => Creatures.Get(k).RunSpeed, "neu_lauf", 0.7, 4.6);

            // Angriffe: jeder in seiner Zeit, vom Ausholen bis zum Nachschwung
            foreach (var (kind, name, away, gap, height, moments) in new[]
                     {
                         (Thorny, "dorn", 3.0, 1.1, 0.8, new[] { 0.3, 0.55, 0.66, 1.0 }), (Small, "huscher", 1.9, 0.6, 0.25, [0.12, 0.2, 0.28, 0.45]),
                         (Heavy, "erz", 5.0, 1.7, 0.9, [0.35, 0.7, 0.93, 1.2]),
                     })
            {
                await Raise(kind != Small);
                Put(kind, 0, away, -gap, Right);
                Put(kind, 0, away, gap, Camera + 0.4);
                await Look(height, away);
                var ids = shown.ToList();
                for (int i = 0; i < moments.Length; i++)
                {
                    await ShotAfter(moments[i], () => ids.ForEach(s.Entities.Strike), $"neu_angriff_{name}_{i + 1}");
                    await Seconds(AnimalMotion.QuakeSeconds + 0.1 - moments[i]);
                }
                await ShotAfter(0.1, () => ids.ForEach(s.Entities.Hurt), $"neu_getroffen_{name}");
                await Seconds(0.4);
                Clear();
            }

            // das Beben: Ein Ring aus Staub läuft über den Boden, Steinchen springen hoch
            Put(Heavy, 0, 5.4, 0, Camera + 0.6);
            await Look(0.6, 5.2);
            foreach (var (t, name) in new[] { (0.1, 1), (0.3, 2), (0.6, 3) })
            {
                int calm = s.Particles.Sim.Count;
                s.Entities.Strike(shown[0]);
                await Seconds(AnimalMotion.QuakeLead);
                await ShotAfter(t, () => s.Particles.OnQuake(s.Client.Entities[shown[0]].Position), $"neu_beben_{name}");
                if (s.Particles.Sim.Count < calm + 40) Fail($"nur {s.Particles.Sim.Count - calm} Teilchen beim Beben");
                await Seconds(1.6);
            }
            Clear();

            // der Dorn im Flug, von der Seite: Er steckt nicht im Boden und zeigt in seine Richtung
            Put(Thorny, 0, 3.6, -2.2, Left);
            await Look(0.8, 3.4);
            var mouth = new Vec3d(stand.X + 0.5 - 3.6, ground + 1.04, stand.Z + 0.5 - 1.3);
            int thorn = --_dummy;
            await ShotAfter(0.12, () =>
            {
                var flying = new ClientEntity(thorn, EntityKind.Projectile, mouth + new Vec3d(0, 0, 0.9), (float)Left, ItemIds.Thorn, Hunting.PackPitch(0.05));
                s.Client.Entities[thorn] = flying;
                s.Entities.Add(flying);
                s.Particles.OnThornHusks(mouth, 10);
            }, "neu_dorn_flug");
            s.Client.Entities.Remove(thorn);
            s.Entities.Remove(thorn);
            Clear();

            // Tod: Jeder vergeht auf seine Weise, Krümel fliegen, danach ist die Stelle leer
            await Raise(true);
            foreach (var (t, name) in new[] { (0.2, 1), (0.5, 2), (0.9, 3), (1.6, 4) })
            {
                Put(Thorny, 0, 3.9, -1.7, Side);
                Put(Small, 0, 2.9, -0.2, Side);
                Put(Heavy, 0, 4.4, 1.6, Side);
                await Look(0.5, 3.8);
                int crumbs = s.Particles.Sim.Count;
                await ShotAfter(t, () =>
                {
                    foreach (int id in shown)
                    {
                        s.Entities.Hurt(id);
                        s.Client.Entities.Remove(id);
                        s.Entities.Remove(id);
                    }
                    shown.Clear();
                    if (s.Entities.DyingCount != 3) Fail($"{s.Entities.DyingCount} Monster vergehen statt 3");
                    if (s.Particles.Sim.Count < crumbs + 70) Fail($"nur {s.Particles.Sim.Count - crumbs} Krümel");
                }, $"neu_tod_{name}");
                await Until(() => s.Entities.DyingCount == 0, 6, "die toten Monster verschwinden");
            }

            // Am Tag leiden sie; Dornspucker und Huscher vergehen auch ohne Treffer, der Erzrücken nicht
            s.Entities.PainForTest = null;
            Put(Thorny, 0, 3.6, -1.7, Camera + 0.3);
            Put(Small, 0, 2.7, -0.2, Camera + 0.3);
            Put(Heavy, 0, 4.4, 1.7, Camera - 0.3);
            await Look(0.7, 3.8);
            await Until(() => shown.All(id => s.Entities.PainOf(id) > 0.9f), 3, "die Monster leiden im Tageslicht");
            await Seconds(2);
            Shot("neu_tageslicht_schutz");
            foreach (int id in shown)
            {
                s.Client.Entities.Remove(id);
                s.Entities.Remove(id);
            }
            shown.Clear();
            if (s.Entities.DyingCount != 2) Fail($"{s.Entities.DyingCount} Monster vergehen am Tag ohne Treffer statt 2");
            await Until(() => s.Entities.DyingCount == 0, 6, "sie sind vergangen");

            // Nacht: Augen und Umrisse; dann eine Fackel in der Mitte
            s.Client.SendChat("/zeit 0");
            await Until(() => s.Client.Calendar.Daylight < 0.2, 5, "Nacht");
            Everyone(4.6);
            await Look(0.8, 4.6);
            await Seconds(1);
            if (shown.Any(id => s.Entities.PainOf(id) > 0.05f)) Fail("im Dunkeln leiden die Monster unter Licht");
            Shot("neu_nacht");
            var torch = At(-9, -25);
            server.SetBlocks([(torch, BlockIds.Torch)]);
            await Until(() => shown.All(id => s.Entities.PainOf(id) > 0.6f), 5, "die Monster an der Fackel leiden");
            await Seconds(1.5);
            Shot("neu_im_licht");
            Clear();
            server.SetBlocks([(torch, BlockIds.Air)]);
            s.Client.SendChat("/zeit 10");
            await Seconds(0.5);
        }

        await (part switch { MeadowPart.Acts => Acts(), MeadowPart.Monsters => Monsters(), MeadowPart.Newcomers => Newcomers(), _ => Portraits() });

        s.Player.Body.Position = home + (stand.Center - home) * 0.5 + new Vec3d(0, 3, 0);
        await Seconds(0.3);
        s.Player.Body.Position = home;
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Until(() => server.PositionForTest("Probe") is { } p && (p - home).Length < 1, 3, "wieder am Ausgangspunkt");
    }
}
