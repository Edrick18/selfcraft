using System;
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
/// Jagd: Bogen und Speer in der Hand, mit gehaltener rechter Maustaste spannen und ausholen, loslassen. Pfeil und Speer stecken in
/// der Bretterwand, der Pfeil auf ein Schaf trifft, und am Ende liegt alles wieder im Inventar.
/// </summary>
public partial class Probe
{
    private async Task BowAndSpear(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        var area = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int a = -3; a <= 10; a++)
        for (int sd = -5; sd <= 5; sd++)
        {
            area.Add((feet.Offset(a, -1, sd), BlockIds.Granite));
            for (int up = 0; up <= 4; up++) area.Add((feet.Offset(a, up, sd), BlockIds.Air));
        }
        for (int sd = -2; sd <= 2; sd++)
        for (int up = 0; up <= 3; up++) area.Add((feet.Offset(7, up, sd), BlockIds.Planks));
        var ground = Stage(s, area);
        await Until(() => s.Client.World.GetBlock(feet.Offset(7, 1, 0)) == BlockIds.Planks, 3, "Zielwand steht");
        var stand = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);

        void Look(Vec3d target, Vec3d? from = null)
        {
            var at = from ?? stand;
            var d = target - (at + new Vec3d(0, 1.62, 0));
            s.Player.Body.Position = at;
            s.Player.Body.Yaw = Math.Atan2(-d.X, -d.Z);
            s.Player.Body.Pitch = Math.Atan2(d.Y, Math.Sqrt(d.X * d.X + d.Z * d.Z));
        }
        void Mouse(bool pressed) =>
            Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, ButtonIndex = MouseButton.Right, Pressed = pressed });
        int Slot(ushort id) => Enumerable.Range(0, Inventory.HotbarSize).First(i => s.Client.Inventory[i].Id == id);
        int Heard(Sound sound) => s.Audio.PlayedCount(sound);
        var wallCenter = new Vec3d(feet.X + 7, feet.Y + 1.6, feet.Z + 0.5);
        var shots = () => s.Client.Entities.Values.Where(e => e.Kind == EntityKind.Projectile).ToArray();

        s.Client.SendChat("/zeit 12");
        foreach (var give in new[] { "/gib simple_bow", "/gib flint_arrow 6", "/gib flint_spear" }) s.Client.SendChat(give);
        await Until(() => s.Client.Inventory.CountOf(ItemIds.FlintArrow) == 6 && s.Client.Inventory.CountOf(ItemIds.FlintSpear) >= 1
            && s.Client.Inventory.CountOf(ItemIds.SimpleBow) >= 1, 4, "Bogen, Pfeile, Speer");
        server.NoShotBreakForTest = true;

        // Bogen
        s.Client.SelectSlot(Slot(ItemIds.SimpleBow));
        Look(wallCenter);
        await Seconds(1.0);
        Shot("230_bogen_in_der_hand");
        int draws = Heard(Sound.BowDraw), twangs = Heard(Sound.BowShot), hits = Heard(Sound.ArrowHit);
        Mouse(true);
        await Seconds(1.2);
        Note($"Gespannt: {s.Player.DrawProgress:0.00}, Pfeil auf der Sehne: {s.Player.ArrowNocked}");
        if (s.Player.DrawProgress < 0.95 || !s.Player.ArrowNocked) Fail("der Bogen wird nicht gespannt");
        Shot("231_bogen_gespannt");
        Mouse(false);
        await Until(() => s.Client.Inventory.CountOf(ItemIds.FlintArrow) == 5 && shots() is [{ } a] && Math.Abs(a.Position.X - (feet.X + 7)) < 0.3, 3,
            "der Pfeil steckt in der Wand");
        await Seconds(0.4);
        var arrow = shots()[0];
        var heading = s.Entities.ShotHeading(arrow.Id);
        Note($"Pfeil bei {arrow.Position}, Richtung {heading}");
        if (heading is not { X: > 0.8 }) Fail("der Pfeil zeigt nicht in die Wand");
        if (Heard(Sound.BowDraw) == draws || Heard(Sound.BowShot) == twangs || Heard(Sound.ArrowHit) == hits) Fail("Bogen oder Einschlag ist nicht zu hören");

        // Speer
        s.Client.SelectSlot(Slot(ItemIds.FlintSpear));
        Look(wallCenter + new Vec3d(0, 0, 0.9));
        await Seconds(0.8);
        Shot("232_speer_in_der_hand");
        int throws = Heard(Sound.SpearThrow);
        Mouse(true);
        await Seconds(0.9);
        if (s.Player.DrawProgress < 0.95) Fail("der Speer wird nicht ausgeholt");
        Shot("233_speer_ausgeholt");
        Mouse(false);
        await Until(() => s.Client.Inventory.CountOf(ItemIds.FlintSpear) == 0 && shots().Count(e => e.ItemId == ItemIds.FlintSpear) == 1, 3, "der Speer fliegt");
        await Seconds(1.0);
        if (Heard(Sound.SpearThrow) == throws) Fail("der Wurf ist nicht zu hören");
        Look(wallCenter + new Vec3d(0, 0, 0.3), new Vec3d(feet.X + 4.5, feet.Y, feet.Z - 1.2));
        await Seconds(0.8);
        Shot("234_pfeil_und_speer_in_der_wand");

        // Schaf
        var at = feet.Offset(4, 0, 3);
        int sheep = server.SpawnAnimalForTest(EntityKind.Sheep, Livestock.Male, new Vec3d(at.X + 0.5, at.Y, at.Z + 0.5));
        await Until(() => s.Client.Entities.ContainsKey(sheep), 3, "Schaf");
        float before = server.AnimalForTest(sheep)!.Value.Health;
        s.Client.SelectSlot(Slot(ItemIds.SimpleBow));
        Look(s.Client.Entities[sheep].Position + new Vec3d(0, 0.7, 0));
        Mouse(true);
        await Seconds(1.2);
        Look(s.Client.Entities[sheep].Position + new Vec3d(0, 0.75, 0));
        await Seconds(0.05);
        Mouse(false);
        await Until(() => server.AnimalForTest(sheep) is not { } now || now.Health < before, 3, "das Schaf ist getroffen");
        Note($"Schaf: {before} → {server.AnimalForTest(sheep)?.Health}");
        await Seconds(0.2);
        Shot("235_schaf_getroffen");
        server.RemoveCreatureForTest(sheep);

        // Einsammeln: an die Wand stellen
        s.Client.SelectSlot(Slot(ItemIds.SimpleBow));
        s.Player.Body.Position = new Vec3d(feet.X + 6.2, feet.Y, feet.Z + 0.5);
        await Until(() => s.Client.Inventory.CountOf(ItemIds.FlintSpear) == 1, 4, "der Speer ist wieder da");
        var spear = Room(s).Select(i => s.Client.Inventory[i]).First(x => x.Id == ItemIds.FlintSpear);
        Note($"Speer wieder eingesammelt, Abnutzung {spear.Data}; Pfeile {s.Client.Inventory.CountOf(ItemIds.FlintArrow)}");
        if (spear.Data != 1) Fail("der Speer nutzt sich beim Treffer nicht ab");

        server.NoShotBreakForTest = false;
        s.Player.Body.Position = stand;
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        server.SetBlocks(ground);
        await Seconds(0.5);
    }

    /// <summary>
    /// Baut eine Bühne und gibt zurück, was vorher dort war. Die Jagd-Schritte stellen das am Ende wieder her, sonst läuft im
    /// Grafik-Schritt danach das Quellwasser über die planierte Fläche.
    /// </summary>
    private static (BlockPos, ushort)[] Stage(GameSession s, System.Collections.Generic.List<(BlockPos, ushort)> area)
    {
        var before = area.Select(b => b.Item1).Distinct().OrderBy(p => p.Y).Select(p => (p, s.Client.World.GetBlock(p))).ToArray();
        s.Server!.SetBlocks([.. area]);
        return before;
    }

    /// <summary>
    /// Jagd, Teil 2: alles Neue im Inventar, jeder Bogen voll gespannt, jede Armbrust (auch Druckluftharpune und Betäubungsgewehr) beim
    /// Laden und geladen; die Repetierarmbrust schießt bei gehaltener Taste weiter. Jede Waffe bekommt das jüngste Geschoss, das nach
    /// <see cref="Hunting.Fits"/> zu ihr passt, elektrische dazu volle Ladung. Schusswaffen laden anders und haben eigene Schritte (Probe.Guns).
    /// </summary>
    private async Task Arsenal(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        var area = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int a = -3; a <= 14; a++)
        for (int sd = -5; sd <= 5; sd++)
        {
            area.Add((feet.Offset(a, -1, sd), BlockIds.Granite));
            for (int up = 0; up <= 4; up++) area.Add((feet.Offset(a, up, sd), BlockIds.Air));
        }
        for (int sd = -3; sd <= 3; sd++)
        for (int up = 0; up <= 3; up++) area.Add((feet.Offset(9, up, sd), BlockIds.Planks));
        var ground = Stage(s, area);
        await Until(() => s.Client.World.GetBlock(feet.Offset(9, 1, 0)) == BlockIds.Planks, 3, "Zielwand steht");
        var stand = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        void Look()
        {
            s.Player.Body.Position = stand;
            s.Player.Body.Yaw = -Math.PI / 2;
            s.Player.Body.Pitch = 0.02;
        }
        void Mouse(bool pressed) =>
            Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, ButtonIndex = MouseButton.Right, Pressed = pressed });
        s.Client.SendChat("/zeit 12");

        var items = Hunting.Launchers.Select(l => l.Item).Concat(Hunting.Projectiles.Select(p => p.Item))
            .Concat(Metals.ToolMetals.Select(Hunting.Arrowhead)).ToList();
        var room = Room(s);
        var before = room.Select(i => s.Client.Inventory[i]).ToArray();
        for (int i = 0; i < room.Length; i++)
            server.SetSlotForTest("Probe", room[i], i < items.Count ? new ItemStack(items[i], ItemRegistry.Get(items[i]).Durability > 0 ? 1 : 8) : ItemStack.Empty);
        await Until(() => s.Client.Inventory[0].Id == items[0], 3, "Arsenal im Inventar");
        s.SetInventoryOpen(true);
        await Seconds(0.8);
        Shot("236_arsenal_im_inventar");
        s.SetInventoryOpen(false);
        foreach (int i in room) server.SetSlotForTest("Probe", i, ItemStack.Empty);

        int photo = 237;
        var launchers = Hunting.Launchers.Where(l => l.Gun is null).ToArray();
        foreach (var l in launchers)
        {
            string key = ItemRegistry.Get(l.Item).Key;
            ushort ammo = Hunting.Projectiles.Where(p => p.Epoch <= l.Epoch && Hunting.Fits(l, p.Item)).OrderBy(p => p.Epoch).Last().Item;
            var full = ElectricItems.Charged(new ItemStack(l.Item, 1), ElectricItems.FullCharge(l.Item));
            if (l.Powered && ElectricItems.ChargeOf(full) < l.ShotCharge * l.Magazine) Fail($"{key}: keine Ladung");
            server.SetSlotForTest("Probe", 0, full);
            server.SetSlotForTest("Probe", 1, new ItemStack(ammo, 12));
            await Until(() => s.Client.Inventory[0].Id == l.Item && s.Client.Inventory[1].Id == ammo && s.Client.Inventory[1].Count == 12, 3, $"{key} und Munition");
            s.Client.SelectSlot(0);
            Look();
            await Seconds(0.6);
            Mouse(true);
            if (l.Crossbow)
            {
                await Seconds(l.Draw * 0.6);
                if (!s.Player.RigShown) Fail($"{key}: beim Laden sind die Hände nicht zu sehen");
                Shot($"{photo++}_{key}_laden");
                await Until(() => Hunting.Loaded(s.Client.Inventory[0]).Count == l.Magazine, l.Draw + 2, $"{key} geladen");
                Mouse(false);
                await Seconds(0.6);
                if (!s.Player.RigShown) Fail($"{key}: geladen nicht im Anschlag");
                Shot($"{photo++}_{key}_geladen");
                Mouse(true);
                await Seconds(l.Auto ? 2.2 : 0.15);
                Mouse(false);
                await Until(() => Hunting.Loaded(s.Client.Inventory[0]).Count < l.Magazine, 2, $"{key} geschossen");
                await Seconds(0.2);
                int left = Hunting.Loaded(s.Client.Inventory[0]).Count;
                int used = ElectricItems.ChargeOf(full) - ElectricItems.ChargeOf(s.Client.Inventory[0]);
                Note($"{key} mit {ItemRegistry.Get(ammo).Key}: {l.Magazine - left} Schuss, {left} im Magazin{(l.Powered ? $", {used} Ladung verbraucht" : "")}");
                if (l.Auto && left > l.Magazine - 3) Fail($"{key}: schießt bei gehaltener Taste nicht weiter");
                if (!l.Auto && left != l.Magazine - 1) Fail($"{key}: ein Druck auf die Taste gibt {l.Magazine - left} Schuss statt einem");
                if (used != l.ShotCharge * (l.Magazine - left)) Fail($"{key}: {used} Ladung für {l.Magazine - left} Schuss");
            }
            else
            {
                await Seconds(l.Draw + 0.4);
                if (s.Player.DrawProgress < 0.99 || !s.Player.ArrowNocked || !s.Player.RigShown) Fail($"{key} wird nicht gespannt");
                Shot($"{photo++}_{key}_gespannt");
                Mouse(false);
                await Until(() => s.Client.Inventory[1].Count == 11, 3, $"{key} geschossen");
                Note($"{key} mit {ItemRegistry.Get(ammo).Key} geschossen");
            }
            await Seconds(0.7);
        }
        Note($"Arsenal: {launchers.Length} Waffen geschossen, die letzte war {ItemRegistry.Get(launchers[^1].Item).Name}");
        // an die Wand stellen und die Geschosse einsammeln, sonst liegen sie nachher auf der Wiese
        s.Player.Body.Position = new Vec3d(feet.X + 8.2, feet.Y, feet.Z + 0.5);
        await Seconds(1.0);
        for (int i = 0; i < room.Length; i++) server.SetSlotForTest("Probe", room[i], before[i]);
        s.Player.Body.Position = stand;
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        server.SetBlocks(ground);
        await Seconds(0.5);
    }

    /// <summary>
    /// Beute der Monster: Der Spieler erschlägt drei Schlickgänger und drei Klüftlinge vom Server, und was sie fallen lassen, liegt am Boden
    /// und lässt sich aufsammeln. Dazu die Tabelle der Gegner im Lexikon.
    /// </summary>
    private async Task MonsterLoot(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        var area = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int a = -3; a <= 8; a++)
        for (int sd = -5; sd <= 5; sd++)
        {
            area.Add((feet.Offset(a, -1, sd), BlockIds.Planks));
            for (int up = 0; up <= 4; up++) area.Add((feet.Offset(a, up, sd), BlockIds.Air));
        }
        var ground = Stage(s, area);
        await Until(() => s.Client.World.GetBlock(feet.Offset(8, -1, 5)) == BlockIds.Planks, 3, "Boden steht");
        var stand = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        void Look(Vec3d from, Vec3d at)
        {
            var d = at - (from + new Vec3d(0, 1.62, 0));
            s.Player.Body.Position = from;
            s.Player.Body.Yaw = Math.Atan2(-d.X, -d.Z);
            s.Player.Body.Pitch = Math.Atan2(d.Y, Math.Sqrt(d.X * d.X + d.Z * d.Z));
        }
        int Lying(ushort item, Vec3d at) => s.Client.Entities.Values.Where(e => e.Kind == EntityKind.Item && e.ItemId == item && (e.Position - at).Length < 2).Sum(e => e.Count);

        s.Client.SendChat("/zeit 12");
        var room = Room(s);
        var before = room.Select(i => s.Client.Inventory[i]).ToArray();
        foreach (int i in room) server.SetSlotForTest("Probe", i, ItemStack.Empty);
        ushort axe = ToolForms.Of(Metal.Steel, ToolForm.GreatAxe);
        server.SetSlotForTest("Probe", 0, new ItemStack(axe, 1));
        await Until(() => s.Client.Inventory[0].Id == axe && s.Client.Inventory[1].IsEmpty, 3, "Zweihandaxt");
        s.Client.SelectSlot(0);
        server.KeepPredatorsAwayForTest = false; // sonst verschwänden auch diese Monster

        var foes = new[] { (Kind: EntityKind.Mudwalker, At: stand + new Vec3d(3, 0, -1.3)), (Kind: EntityKind.Crawler, At: stand + new Vec3d(3, 0, 1.3)),
            (Kind: EntityKind.Spitter, At: stand + new Vec3d(3, 0, -3.9)), (Kind: EntityKind.Hulk, At: stand + new Vec3d(3, 0, 3.9)) };
        // Hier geht es um die Beute, nicht um den Kampf: Die Monster kommen angeschlagen, und der erste Schlag tötet. Sonst vergeht am hellen Tag
        // mancher Schlickgänger ohne Beute, ehe die Axt zum zweiten Mal trifft, und der Erzrücken erschlägt den Spieler ohne Rüstung
        double pause = ItemRegistry.Tool(axe)!.Blow.Seconds;
        foreach (var (kind, at) in foes)
        {
            var def = Creatures.Get(kind);
            for (int n = 0; n < 3; n++)
            {
                Look(at - new Vec3d(3, 0, 0), at + new Vec3d(0, def.Height * 0.6, 0)); // so weit reicht die Axt, und Liegendes sammelt man von dort nicht auf
                await Seconds(pause); // bis man wieder ausholen kann
                int foe = server.SpawnWildForTest(kind, at);
                server.MonsterMoodForTest(foe, health: 1);
                await Until(() => s.Client.Entities.ContainsKey(foe), 3, $"{def.Name} ist da");
                await Until(() =>
                {
                    if (!s.Client.Entities.ContainsKey(foe)) return true;
                    server.MoveAnimalForTest(foe, at);
                    s.Client.Attack(foe);
                    return false;
                }, 8, $"{def.Name} ist erlegt");
            }
            await Until(() => s.Entities.DyingCount == 0, 5, $"{def.Name} ist zerfallen");
            Note($"Beute von drei Mal {def.Name}: {string.Join(", ", def.Drops.Select(d => $"{Lying(d.Item, at)} {ItemRegistry.Get(d.Item).Name}"))}");
            if (Lying(def.Drops[0].Item, at) is var got and (< 3 or > 12)) Fail($"{def.Name}: {got} {ItemRegistry.Get(def.Drops[0].Item).Name} am Boden");
        }
        if (s.Client.Entities.Values.Any(e => Remains.Is(e.Kind) && (e.Position - stand).Length < 6)) Fail("ein Monster hinterlässt einen Kadaver");
        server.KeepPredatorsAwayForTest = true;
        s.Client.SelectSlot(8); // leere Hand: die Axt verdeckt sonst den Feuerstein
        Look(stand + new Vec3d(0.6, 0, 0), stand + new Vec3d(3, 0, 0));
        await Seconds(0.9);
        Shot("monsterbeute_1_beide");
        foreach (var ((_, at), name) in foes.Zip(new[] { "2_schlickgaenger", "3_klueftling", "5_dornspucker", "6_erzruecken" }))
        {
            Look(at - new Vec3d(1.9, 0, 0), at);
            await Seconds(0.5);
            Shot("monsterbeute_" + name);
        }

        // aufsammeln: einfach darüberlaufen
        foreach (var (kind, at) in foes)
        {
            s.Player.Body.Position = at;
            ushort first = Creatures.Get(kind).Drops[0].Item;
            await Until(() => Lying(first, at) == 0 && s.Client.Inventory.CountOf(first) >= 3, 4, $"{ItemRegistry.Get(first).Name} aufgesammelt");
        }

        s.OpenLexicon("guide:kampf");
        await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:kampf", 3, "Lexikon: Kampf");
        await Seconds(0.4);
        if (s.LexiconScreen.Overflow() is { } problem) Fail($"Lexikon, Kampf: {problem}");
        s.LexiconScreen.ScrollForProbe(200);
        await Seconds(0.3);
        Shot("monsterbeute_4_lexikon");
        s.CloseLexicon();
        s.Client.SelectSlot(0);

        for (int i = 0; i < room.Length; i++) server.SetSlotForTest("Probe", room[i], before[i]);
        s.Player.Body.Position = stand;
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        server.SetBlocks(ground);
        await Seconds(0.5);
    }
}
