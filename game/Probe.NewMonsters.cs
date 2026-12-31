using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Players;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Selfcraft.Game.Player;
using Loot = Selfcraft.Core.Content.MonsterLoot;

namespace Selfcraft.Game;

/// <summary>
/// Monster der Gegenden (0.41): „Gegendmonster“ zeigt die sechs Arten auf ihrem Boden, versteckt, im Angriff und neben den vorhandenen Tieren,
/// „Gegendkampf“ lässt echte vom Server gegen den Spieler antreten, „Monsterbeute“ zeigt Stoffe, Geräte und Trophäen. Fotos 11100–11149.
/// </summary>
public partial class Probe
{
    private static readonly (EntityKind Kind, string Name, double Away, double Gap, double Height, ushort Ground, double[] Moments)[] Regional =
    [
        (EntityKind.Bogmaw, "moorschlund", 2.9, 1.8, 0.35, Soil.Grass(4), [0.35, 0.65, 0.78, 1.1]),
        (EntityKind.Duneplow, "duenenpflug", 3.1, 1.9, 0.4, BlockIds.Sand, [0.3, 0.55, 0.7, 1.0]),
        (EntityKind.Rimestilt, "firnstelzer", 3.8, 1.9, 1.0, BlockIds.Firn, [0.4, 0.75, 0.87, 1.2]),
        (EntityKind.Stumpling, "borkenwicht", 3.0, 1.6, 0.6, Soil.Grass(2), [0.25, 0.45, 0.56, 0.85]),
        (EntityKind.Palegill, "blindkiemer", 2.5, 1.5, 0.3, BlockIds.Granite, [0.25, 0.45, 0.56, 0.85]),
        (EntityKind.Urnback, "urnenkriecher", 2.3, 1.4, 0.35, BlockIds.Planks, [0.25, 0.45, 0.56, 0.85]),
    ];

    private async Task RegionalMonsterLook(GameSession s)
    {
        var server = s.Server!;
        var (stand, floor) = await BeastMeadow(s);
        s.Client.SendChat("/zeit 12");
        await Seconds(1);
        s.Player.Body.Position = stand;
        s.Entities.PainForTest = 0; // am Tag duckten sie sich sonst vor dem Licht
        int empty = Array.FindIndex(s.Client.Inventory.Snapshot(), 0, 9, x => x.IsEmpty);
        if (empty >= 0) s.Client.SelectSlot(empty);
        const double Right = 0, Left = Math.PI, Camera = -Math.PI / 2;
        var shown = new List<int>();
        int Put(EntityKind kind, double away, double side, double yaw, Mood mood = Mood.Calm, byte variant = 0)
        {
            var e = new ClientEntity(-80000 - ++_beastDummy, kind, new Vec3d(stand.X - away, floor, stand.Z + side), (float)yaw, variant, 60, BeastLook.Pack(0, mood));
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
        async Task Look(double height, double away, double wait = 0.8)
        {
            Face(s, new Vec3d(stand.X - away, floor + height, stand.Z));
            await Seconds(wait);
        }
        async Task Ground(ushort block)
        {
            var at = new Vec3d(stand.X, floor - 1, stand.Z).ToBlockPos();
            var field = new List<(BlockPos, ushort)>();
            for (int x = -12; x <= -1; x++)
            for (int z = -9; z <= 9; z++)
                field.Add((at.Offset(x, 0, z), block));
            server.SetBlocks([.. field]);
            await Until(() => s.Client.World.GetBlock(at.Offset(-1, 0, 9)) == block, 5, "Boden");
        }
        async Task ShotAfter(double t, Action start, string name)
        {
            var from = DateTime.UtcNow;
            start();
            while ((DateTime.UtcNow - from).TotalSeconds < t) await Frame();
            Shot(name);
        }

        int number = 11100;
        foreach (var (kind, name, away, gap, height, ground, moments) in Regional)
        {
            await Ground(ground);
            // von vorn, von der Seite und von hinten
            Put(kind, away, -gap, Camera + 0.75);
            Put(kind, away, 0, Camera + 0.1);
            Put(kind, away, gap, Camera - 0.75);
            await Look(height, away);
            Shot($"{number}_{name}_1_vorn");
            Clear();
            Put(kind, away, -gap, Right);
            Put(kind, away, 0, -Camera + 0.4);
            Put(kind, away, gap, Left);
            await Look(height * 0.9, away);
            Shot($"{number}_{name}_2_seite");
            Clear();
            // versteckt (links), wach (Mitte), im Nachteil (rechts): steckt fest, lauscht
            Put(kind, away, -gap, Camera + 0.5, Mood.Stalk);
            Put(kind, away, 0, Camera + 0.3);
            Put(kind, away, gap, Camera - 0.3, kind == EntityKind.Palegill ? Mood.Alert : Mood.Threat);
            await Look(height * 0.9, away, 1.6);
            Shot($"{number}_{name}_3_versteckt");
            Clear();
            // der Angriff in vier Augenblicken
            Put(kind, away + 0.3, -gap * 0.7, Right + 0.2);
            Put(kind, away + 0.3, gap * 0.7, Camera + 0.35);
            await Look(height, away);
            var ids = shown.ToList();
            for (int i = 0; i < moments.Length; i++)
            {
                await ShotAfter(moments[i], () => ids.ForEach(s.Entities.Strike), $"{number}_{name}_4_angriff_{i + 1}");
                await Seconds(1.6);
            }
            await ShotAfter(0.1, () => ids.ForEach(s.Entities.Hurt), $"{number}_{name}_5_getroffen");
            await Seconds(0.4);
            Clear();
            // Gang quer durchs Bild
            double pace = Creatures.Get(kind).RunSpeed;
            int runner = Put(kind, away, pace * 1.4, Right);
            await Look(height, away);
            var start = s.Client.Entities[runner].Position;
            var clock = DateTime.UtcNow;
            for (int shot = 0; shot < 2;)
            {
                await Frame();
                double t = (DateTime.UtcNow - clock).TotalSeconds;
                s.Client.Entities[runner].Position = start with { Z = start.Z - pace * t };
                if (t < 1.35 + shot * 0.17) continue;
                Shot($"{number}_{name}_6_lauf_{++shot}");
            }
            Clear();
            // Tod: Krümel in seinen Farben, danach ist die Stelle leer
            int dying = Put(kind, away, 0, Right - 0.45);
            await Look(height, away);
            int specks = s.Particles.Sim.Count;
            await ShotAfter(0.3, () =>
            {
                s.Entities.Hurt(dying);
                s.Client.Entities.Remove(dying);
                s.Entities.Remove(dying);
                shown.Clear();
            }, $"{number}_{name}_7_tod");
            if (s.Particles.Sim.Count < specks + 10) Fail($"{name}: nur {s.Particles.Sim.Count - specks} Krümel beim Tod");
            await Until(() => s.Entities.DyingCount == 0, 6, $"{name} ist vergangen");
            number++;
        }

        // Größenvergleich: die sechs in einer Reihe mit einem Menschen, dann neben vorhandenen Tieren und Monstern
        await Ground(Soil.Grass(2));
        var man = new PlayerModel(default(Appearance)) { Rotation = new Vector3(0, (float)Camera, 0) };
        man.SetWorn([0, 0, 0, ItemIds.StrawHat, ItemIds.LinenShirt, ItemIds.LinenTrousers, ItemIds.LinenShoes, 0]);
        man.Position = s.Renderer.ToLocal(new Vec3d(stand.X - 6, floor, stand.Z));
        s.AddChild(man);
        void Everyone()
        {
            double[] at = [-4.0, -2.6, -1.2, 1.2, 2.5, 3.8];
            for (int i = 0; i < Regional.Length; i++) Put(Regional[i].Kind, 6, at[i], Camera + (i % 2 == 0 ? 0.5 : -0.5));
        }
        Everyone();
        await Look(0.8, 6);
        Shot("11106_alle_am_tag");
        s.Client.SendChat("/zeit 0");
        await Until(() => s.Client.Calendar.Daylight < 0.2, 5, "Nacht");
        await Look(0.8, 6, 1.5);
        Shot("11107_alle_bei_nacht");
        s.Client.SendChat("/zeit 12");
        await Until(() => s.Client.Calendar.Daylight > 0.8, 5, "Tag");
        Clear();
        man.QueueFree();
        (EntityKind Kind, byte Variant)[] beasts = [(EntityKind.Fox, 0), (EntityKind.Wolf, 0), (EntityKind.Deer, Livestock.Male), (EntityKind.Pig, 0), (EntityKind.Mudwalker, 0), (EntityKind.Crawler, 0)];
        for (int i = 0; i < 6; i++)
        {
            Put(beasts[i].Kind, 7.4, -4.4 + i * 1.75, Camera + 0.6, variant: beasts[i].Variant);
            Put(Regional[i].Kind, 4.6, -2.9 + i * 1.15, Camera + 0.6);
        }
        await Look(0.6, 6);
        Shot("11108_neben_tieren");
        Clear();

        // im Tageslicht vergehen die Wesen der Nacht, die der Höhlen und Bauwerke nicht
        s.Entities.PainForTest = null;
        for (int i = 0; i < 6; i++) Put(Regional[i].Kind, 4.6, -2.9 + i * 1.15, Camera + 0.4);
        await Look(0.5, 4.6);
        await Until(() => shown.All(id => s.Entities.PainOf(id) > 0.9f), 4, "die Monster leiden im Tageslicht");
        Shot("11109_im_tageslicht");
        Clear();
        s.Client.SendChat("/zeit 10");
    }

    private async Task RegionalMonsterFights(GameSession s)
    {
        var server = s.Server!;
        var (stand, floor) = await BeastMeadow(s);
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 0");
        s.Client.SendChat("/heilen");
        await Until(() => s.Client.Calendar.Daylight < 0.2, 5, "Mitternacht");
        int free = Array.FindIndex(s.Client.Inventory.Snapshot(), 0, 9, x => x.IsEmpty);
        if (free >= 0) s.Client.SelectSlot(free);
        stand += new Vec3d(-14, 0, 6);
        var middle = stand.ToBlockPos();
        (BlockPos, ushort)[] glimmer = [(middle.Offset(-3, 0, -8), BlockIds.Torch), (middle.Offset(-3, 0, 8), BlockIds.Torch)];
        server.SetBlocks(glimmer);
        s.Player.Body.Position = stand;
        server.WalkForTest("Probe", stand);
        await Until(() => server.PositionForTest("Probe") is { } p && (p - stand).Length < 1, 4, "am Platz");
        server.RemoveCreaturesNearForTest(stand, 60);
        await Seconds(1);
        server.KeepPredatorsAwayForTest = false;
        float Health() => s.Client.Stats?.Health ?? 0;

        int number = 11110;
        foreach (var (kind, name, _, _, height, ground, _) in Regional)
        {
            var field = new List<(BlockPos, ushort)>();
            for (int x = -10; x <= 3; x++)
            for (int z = -7; z <= 7; z++)
                field.Add((middle.Offset(x, -1, z), ground));
            server.SetBlocks([.. field]);
            s.Client.SendChat("/heilen");
            await Seconds(0.8);
            float before = Health();
            int struck = s.Entities.StrikeCount;
            // wer wartet, bekommt Besuch: nah genug zum Wecken
            double from = kind is EntityKind.Bogmaw or EntityKind.Urnback ? 3.0 : 6;
            int id = server.SpawnWildForTest(kind, stand - new Vec3d(from, 0, 0));
            Vec3d At() => s.Client.Entities.TryGetValue(id, out var e) ? e.Position : stand - new Vec3d(from, 0, 0);
            await Until(() => s.Client.Entities.ContainsKey(id), 4, $"{name} ist da");
            double phase = 0;
            int seen = struck;
            var still = DateTime.MinValue;
            void Act()
            {
                if (s.Entities.StrikeCount != seen) (seen, still) = (s.Entities.StrikeCount, DateTime.UtcNow.AddSeconds(0.7));
                // Der Borkenwicht kommt nur, wenn man wegsieht; der Blindkiemer nur, wenn man geht
                if (kind == EntityKind.Stumpling && s.Entities.StrikeCount == struck) Face(s, s.Player.Body.Eye + new Vec3d(4, 0, 0));
                else Face(s, At() + new Vec3d(0, height, 0));
                if (DateTime.UtcNow > still) phase += 0.05; // holt er aus, bleibt der Spieler stehen, sonst wiche er dem Biss aus
                double sway = kind == EntityKind.Palegill ? Math.Sin(phase) * 0.8 : 0;
                s.Player.Body.Position = stand with { Y = s.Player.Body.Position.Y, Z = stand.Z + sway };
            }
            await Until(() => { Act(); return s.Entities.StrikeCount > struck; }, 20, $"{name} holt aus");
            double lead = Creatures.Get(kind).StrikeLead;
            var clock = DateTime.UtcNow;
            while ((DateTime.UtcNow - clock).TotalSeconds < lead * 0.5) { Act(); await Frame(); }
            if ((DateTime.UtcNow - clock).TotalSeconds >= lead) // ein Ruckler hat das Ausholen verschluckt: der nächste Angriff zählt
            {
                Note($"{name}: ein Ruckler von {(DateTime.UtcNow - clock).TotalSeconds:0.00} s, zweiter Versuch");
                await Seconds(0.5);
                s.Client.SendChat("/heilen");
                await Seconds(0.5);
                before = Health();
                struck = s.Entities.StrikeCount;
                await Until(() => { Act(); return s.Entities.StrikeCount > struck; }, 20, $"{name} holt noch einmal aus");
                clock = DateTime.UtcNow;
                while ((DateTime.UtcNow - clock).TotalSeconds < lead * 0.5) { Act(); await Frame(); }
            }
            if (Health() < before - 0.1f) Fail($"{name}: beim Ausholen fehlt schon Leben ({(DateTime.UtcNow - clock).TotalSeconds:0.00} von {lead:0.00} s)");
            Shot($"{number}_kampf_{name}_1_ausholen");
            await Until(() => { Act(); return Health() < before - 0.1f; }, 20, $"{name} verletzt");
            Note($"{name}: vom Ausholen bis zum Treffer {(DateTime.UtcNow - clock).TotalSeconds:0.00} s, Ausholen {lead:0.00} s");
            Shot($"{number}_kampf_{name}_2_treffer");
            Note($"{name}: Leben {before:0.0} auf {Health():0.0} aus {(At() - s.Player.WorldPosition).Length:0.0} Blöcken");

            // eine Fackel beendet den Kampf
            var torch = middle.Offset(1, 0, 0);
            server.SetBlocks([(torch, BlockIds.Torch)]);
            await Until(() => s.Client.World.GetBlock(torch) == BlockIds.Torch, 3, "die Fackel brennt");
            await Seconds(0.6);
            s.Client.SendChat("/heilen");
            await Seconds(0.4);
            before = Health();
            await Seconds(3);
            if (Health() < before - 0.01f) Fail($"{name} verletzt im Licht: Leben {before:0.0} auf {Health():0.0}");
            Face(s, At() + new Vec3d(0, height, 0));
            await Seconds(0.3);
            Shot($"{number}_kampf_{name}_3_licht");
            server.RemoveCreaturesNearForTest(stand, 60);
            server.SetBlocks([(torch, BlockIds.Air)]);
            s.Player.Body.Position = stand;
            await Until(() => !s.Client.Entities.ContainsKey(id) && s.Client.World.GetBlock(torch) == BlockIds.Air, 5, "neuer Anfang");
            await Seconds(0.5);
            number++;
        }
        server.KeepPredatorsAwayForTest = true;
        server.SetBlocks([.. glimmer.Select(g => (g.Item1, BlockIds.Air))]);
        s.Client.SendChat("/zeit 10");
        s.Client.SendChat("/heilen");
    }

    private async Task MonsterLootLook(GameSession s)
    {
        var server = s.Server!;
        var kept = s.Client.Inventory.Snapshot();
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        s.Client.SendChat("/heilen");
        server.ClearInventoryForTest("Probe");
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -9; x <= 9; x++)
        for (int z = -10; z <= 6; z++)
        {
            for (int y = -3; y <= -2; y++) b[feet.Offset(x, y, z)] = BlockIds.Granite;
            b[feet.Offset(x, -1, z)] = BlockIds.Planks;
            for (int y = 0; y <= 7; y++) b[feet.Offset(x, y, z)] = BlockIds.Air;
        }
        for (int x = -7; x <= 7; x++)
        for (int y = 0; y <= 3; y++) b[feet.Offset(x, y, -7)] = BlockIds.BrickWall;
        server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
        await Until(() => s.Client.World.GetBlock(feet.Offset(7, 3, -7)) == BlockIds.BrickWall, 10, "Boden und Wand");
        await Seconds(1);

        // Trophäen an den Halterungen
        var trophies = Loot.Kinds.Select(Loot.TrophyOf).ToArray();
        var mounts = trophies.Select((_, i) => feet.Offset(i < 6 ? -5 + i * 2 : -4 + (i - 6) * 2, i < 6 ? 2 : 0, -6)).ToArray();
        server.SetBlocks([.. mounts.Select((p, i) => (p, TrophyIds.MountOf(i % TrophyIds.Shapes)))]);
        await Until(() => s.Client.World.GetBlock(mounts[^1]) != BlockIds.Air, 3, "die Halterungen hängen");
        for (int i = 0; i < mounts.Length; i++) server.PutInContainerForTest(mounts[i], 0, new ItemStack(trophies[i], 1));
        await Until(() => mounts.All(s.Client.Displays.ContainsKey), 5, "die Trophäen hängen");
        await Seconds(1);
        s.Hud.Visible = false;
        async Task Near(string name, Vec3d from, Vec3d to, float fov = 50) =>
            await Closeup(s, () => (s.Renderer.ToLocal(from), s.Renderer.ToLocal(to)), name, fov, 0.4);
        await Near("11120_trophaeen", Spot(feet, 0, 2.0, 0.8), Spot(feet, 0, 1.6, -6.4), 62);
        for (int i = 0; i < mounts.Length; i++)
        {
            double x = mounts[i].X - feet.X, y = mounts[i].Y - feet.Y;
            await Near($"11121_trophaee_{i:00}", Spot(feet, x + 0.75, y + 0.85, -4.9), Spot(feet, x, y + 0.5, -6.3), 45);
        }

        // Dornenstreu, gebundener Sand, Lockurne am Boden
        (BlockPos, ushort)[] placed =
        [
            (feet.Offset(-2, 0, -3), Loot.Caltrops), (feet.Offset(-1, 0, -3), Loot.Caltrops),
            (feet.Offset(1, 0, -3), Loot.BoundSand), (feet.Offset(3, 0, -3), Loot.LureUrn),
        ];
        server.SetBlocks(placed);
        await Until(() => s.Client.World.GetBlock(feet.Offset(3, 0, -3)) == Loot.LureUrn, 3, "die Blöcke stehen");
        await Seconds(0.6);
        await Near("11122_bloecke", Spot(feet, 0.5, 1.7, 0.4), Spot(feet, 0.5, 0.3, -3), 55);
        await Near("11122_dornenstreu", Spot(feet, -1.2, 0.9, -1.6), Spot(feet, -1.5, 0.05, -3), 45);
        await Near("11122_lockurne", Spot(feet, 3.7, 1.1, -1.5), Spot(feet, 3, 0.4, -3), 45);
        server.SetBlocks([.. placed.Select(p => (p.Item1, BlockIds.Air))]);

        // alles am Boden liegend
        ushort[] stuff = [.. Loot.Kinds.Select(Loot.StuffOf)], made = [.. Loot.Kinds.Select(Loot.MadeFrom)];
        for (int i = 0; i < stuff.Length; i++)
        {
            server.DropItemForTest(Spot(feet, -5 + i, 0.3, -4), new ItemStack(stuff[i], 1), 60);
            server.DropItemForTest(Spot(feet, -5 + i, 0.3, -3), new ItemStack(made[i], 1), 60);
            server.DropItemForTest(Spot(feet, -5 + i, 0.3, -2), new ItemStack(trophies[i], 1), 60);
        }
        await Seconds(1.6);
        await Near("11123_am_boden_links", Spot(feet, -3, 1.9, 0.2), Spot(feet, -3, 0, -3), 50);
        await Near("11123_am_boden_mitte", Spot(feet, 0, 1.9, 0.2), Spot(feet, 0, 0, -3), 50);
        await Near("11123_am_boden_rechts", Spot(feet, 3.5, 1.9, 0.2), Spot(feet, 3.5, 0, -3), 50);
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
        s.Hud.Visible = true;

        // im Gepäck, dann jedes in der Hand
        ushort[] all = [.. stuff, .. made, .. trophies];
        for (int i = 0; i < all.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(all[i], 1));
        await Until(() => s.Client.Inventory[all.Length - 1].Id == all[^1], 3, "alles im Gepäck");
        s.SetInventoryOpen(true);
        await Seconds(0.8);
        Shot("11124_gepaeck");
        s.SetInventoryOpen(false);
        LookFrom(s, Spot(feet, 0, 0, 3), Spot(feet, 0, 1.4, -5));
        s.Client.SelectSlot(0);
        ushort[] held = [.. made, Loot.TrophyOf(EntityKind.Bogmaw), Loot.TrophyOf(EntityKind.Stumpling)];
        for (int i = 0; i < held.Length; i++)
        {
            server.ClearInventoryForTest("Probe");
            server.SetSlotForTest("Probe", 0, new ItemStack(held[i], 1));
            await Until(() => s.Client.Inventory[0].Id == held[i], 3, "in der Hand");
            await Seconds(0.7);
            Shot($"11125_hand_{i:00}");
        }

        // Bebenstein wie im Spiel: Rechtsklick, Staub im Ring
        server.SetSlotForTest("Probe", 0, new ItemStack(Loot.QuakeStone, 1));
        await Until(() => s.Client.Inventory[0].Id == Loot.QuakeStone, 3, "der Bebenstein in der Hand");
        await Seconds(0.4);
        int specks = s.Particles.Sim.Count;
        s.Client.SendContent(new UseLootMsg(default, UseLootMsg.NoFace));
        await Until(() => s.Particles.Sim.Count > specks + 20, 3, "der Bebenstein wirbelt Staub auf");
        Shot("11126_bebenstein");

        // Lexikon und Regeln
        foreach (string page in (string[])["guide:monster", "guide:gegendmonster", "guide:monsterbeute", "guide:trophy", "guide:ruinen"])
        {
            s.LexiconScreen.Open(page);
            await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == page, 3, $"Lexikonseite {page}");
            await Seconds(0.6);
            if (s.LexiconScreen.Overflow() is { } over) Fail($"Lexikon {page}: {over}");
            Shot($"11127_lexikon_{page[6..]}_1");
            s.LexiconScreen.ScrollForProbe(420);
            await Seconds(0.3);
            Shot($"11127_lexikon_{page[6..]}_2");
            if (page is "guide:gegendmonster" or "guide:monsterbeute")
            {
                s.LexiconScreen.ScrollForProbe(0);
                await InAllSizes($"11129_lexikon_{page[6..]}", () =>
                {
                    if (s.LexiconScreen.Overflow() is { } wide) Fail($"Lexikon {page} im anderen Fenster: {wide}");
                    return null;
                });
            }
            s.LexiconScreen.Close();
            await Seconds(0.2);
        }
        await Tap(Key.Escape);
        await Seconds(0.4);
        s.Pause.ShowWorldPage();
        s.Pause.RuleList.ShowGroup(RuleGroup.Creatures);
        await Seconds(0.4);
        foreach (string key in (string[])["staerke", "monsterstaerke", "monsterzahl"])
            if (!s.Pause.RuleList.Rows.Any(r => r.Rule.Key == key && r.IsVisibleInTree())) Fail($"Die Regel {key} steht nicht auf der Seite");
        Shot("11128_regeln");
        await InAllSizes("11129_regeln", () => null);
        await Tap(Key.Escape);
        await Seconds(0.2);
        await Tap(Key.Escape);
        await Seconds(0.3);

        for (int i = 0; i < kept.Length; i++) server.SetSlotForTest("Probe", i, kept[i]);
        s.Client.SendChat("/zeit 10");
    }
}
