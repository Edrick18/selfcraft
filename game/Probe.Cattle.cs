using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Auerochse und Halfter (Bronzezeit): Stier, Kuh und Kalb allein und neben Ziege und Hirsch, beim Fressen, Gehen, Stoßen und als Kadaver, eine
/// echte Herde auf der Wiese; dann das Halfter mit der Maus anlegen, führen und wieder abnehmen, das Seil aus Spielersicht und bei einem Mitspieler.
/// </summary>
public partial class Probe
{
    /// <summary>Eine frische Wiese vor dem Spieler (nach −Z) mit etwas Gras darauf; ringsum wird aufgeräumt.</summary>
    private async Task CattleMeadow(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 10");
        var stage = new List<(BlockPos, ushort)>();
        for (int x = -16; x <= 16; x++)
        for (int z = -36; z <= 5; z++)
        {
            stage.Add((feet.Offset(x, -1, z), Soil.Grass(2)));
            for (int up = 0; up <= 8; up++) stage.Add((feet.Offset(x, up, z), up == 0 && z < -13 && (x * 7 + z * 13 + x * z) % 5 == 0 ? BlockIds.TallGrass : BlockIds.Air));
        }
        server.SetBlocks([.. stage]);
        await Until(() => s.Client.World.GetBlock(feet.Offset(16, -1, 5)) == Soil.Grass(2) && s.Client.World.GetBlock(feet.Offset(16, 4, 5)) == BlockIds.Air, 10, "Wiese für die Rinder");
        server.RemoveCreaturesNearForTest(Spot(feet, 0, 0, -14), 60);
        await Seconds(1.5);
    }

    private async Task Cattle(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        await CattleMeadow(s, feet);
        var shown = new List<int>();
        const double Right = -Math.PI / 2, Left = Math.PI / 2, Camera = Math.PI; // Blickrichtung der Tiere, vom Betrachter aus

        int Put(EntityKind kind, byte variant, double x, double z, double yaw, bool graze = false, int count = 60)
        {
            // Kennung so wählen, dass das Tier in den nächsten Sekunden frisst oder eben nicht
            for (int tries = 0; tries < 4000; tries++)
            {
                _dummy--;
                float now = AnimalMotion.GrazeAt(s.Entities.Time + 0.6, _dummy), soon = AnimalMotion.GrazeAt(s.Entities.Time + 2.6, _dummy);
                if (graze ? now >= 1 && soon >= 1 : now <= 0 && soon <= 0) break;
            }
            var e = new ClientEntity(_dummy, kind, Spot(feet, x, 0, z), (float)yaw, variant, count);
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
        async Task Take(string name, double x, double y, double z, double tx, double ty, double tz, double wait = 0.7)
        {
            LookFrom(s, Spot(feet, x, y, z), Spot(feet, tx, ty, tz));
            await Seconds(wait);
            Shot(name);
        }

        // Alle drei schräg von vorn, dann von der Seite, der Stier frisst
        Put(EntityKind.Cattle, Livestock.Female, -2.1, -5, Camera + 0.7);
        Put(EntityKind.Cattle, Livestock.Male, 1.0, -5.4, Camera - 0.65);
        Put(EntityKind.Cattle, Livestock.Baby, -0.3, -3.6, Camera + 0.4);
        await Take("rind_1_familie", 0, 0, 0, -0.2, 0.85, -5);
        Clear();
        Put(EntityKind.Goat, Livestock.Male, -4.4, -6.6, Right);
        Put(EntityKind.Deer, Livestock.Male, -2.3, -6.6, Right);
        Put(EntityKind.Cattle, Livestock.Female, 0.8, -6.6, Right);
        Put(EntityKind.Cattle, Livestock.Male, 4.2, -6.6, Right);
        await Take("rind_2_neben_ziege_und_hirsch", 0, 0, 0.6, 0.1, 0.8, -6.6);
        Clear();
        Put(EntityKind.Cattle, Livestock.Female, -2.4, -5.4, Right, graze: true);
        Put(EntityKind.Cattle, Livestock.Male, 1.6, -5.4, Left, graze: true);
        Put(EntityKind.Cattle, Livestock.BabyFemale, -0.5, -3.7, Right, graze: true);
        await Take("rind_3_grasen", 0, 0, 0, -0.2, 0.6, -5.2);
        Clear();
        Put(EntityKind.Cattle, Livestock.Male, 0.25, -2.7, Camera - 0.45);
        await Take("rind_4_kopf_stier", 0, 0, 0, 0.15, 1.35, -2);
        Clear();
        Put(EntityKind.Cattle, Livestock.Female, -0.2, -2.5, Camera + 0.6);
        await Take("rind_5_kopf_kuh", 0, 0, 0, -0.1, 1.2, -2);
        Clear();

        // Im Schritt und im Lauf quer durchs Bild
        foreach (var (name, speed) in new[] { ("rind_6_schritt", 1.4), ("rind_7_lauf", 5.8) })
        {
            (byte Variant, double From, double Z)[] line = [(Livestock.Male, 0.6, -6.6), (Livestock.Female, -3, -6), (Livestock.Baby, -1.4, -4.4)];
            foreach (var x in line) Put(EntityKind.Cattle, x.Variant, x.From - speed * 1.6, x.Z, Right);
            LookFrom(s, Spot(feet, 0, 0, 0.5), Spot(feet, -0.6, 0.8, -6));
            await Seconds(0.4);
            var start = DateTime.UtcNow;
            for (bool taken = false; !taken;)
            {
                await Frame();
                double t = (DateTime.UtcNow - start).TotalSeconds;
                for (int i = 0; i < line.Length; i++) s.Client.Entities[shown[i]].Position = Spot(feet, line[i].From + speed * (t - 1.6), 0, line[i].Z);
                if (t < 1.6) continue;
                Shot(name);
                taken = true;
            }
            Clear();
        }

        // Stoß von unten: ausholen und treffen
        foreach (var (name, after) in new[] { ("rind_8_stoss_ausholen", 0.12), ("rind_9_stoss_treffen", 0.26) })
        {
            int bull = Put(EntityKind.Cattle, Livestock.Male, -0.6, -4.6, Right + 0.25);
            LookFrom(s, Spot(feet, 0, 0, 0), Spot(feet, 0.1, 0.8, -4.6));
            await Seconds(0.8);
            var start = DateTime.UtcNow;
            s.Entities.Strike(bull);
            while ((DateTime.UtcNow - start).TotalSeconds < after) await Frame();
            Shot(name);
            Clear();
        }

        // Kadaver, ausgenommener Kadaver, Knochen
        void Dead(EntityKind kind, byte variant, double x, double z, bool butchered)
        {
            int id = --_dummy;
            var e = kind == EntityKind.Bones
                ? new ClientEntity(id, EntityKind.Bones, Spot(feet, x, 0, z), 0.5f, (ushort)EntityKind.Cattle, 1)
                : new ClientEntity(id, EntityKind.Carcass, Spot(feet, x, 0, z), (float)Right, (ushort)EntityKind.Cattle, Remains.Pack(0.7, butchered, variant));
            s.Client.Entities[id] = e;
            s.Entities.Add(e);
            shown.Add(id);
        }
        Dead(EntityKind.Carcass, Livestock.Male, -1.9, -4.8, false);
        Dead(EntityKind.Carcass, Livestock.Female, 1.7, -5.2, true);
        Dead(EntityKind.Bones, 0, 0.3, -2.8, false);
        await Take("rind_10_kadaver_und_knochen", 0, 0.6, 0, 0, 0.2, -4.6);
        Clear();

        // Eine echte Herde vom Server, wie man sie auf der Wiese trifft
        var herd = server.SpawnHerdForTest(EntityKind.Cattle, Spot(feet, 0, 0, -15));
        if (herd.Length < 3) herd = [.. herd, .. server.SpawnHerdForTest(EntityKind.Cattle, Spot(feet, 4, 0, -19))];
        await Until(() => herd.All(id => s.Client.Entities.ContainsKey(id)), 5, "die Herde ist gemeldet");
        LookFrom(s, Spot(feet, 0, 0, -3), Spot(feet, 0, 0.8, -15));
        await Seconds(4);
        Shot("rind_11_herde");
        Note("Herde: " + string.Join(", ", herd.Select(id => server.AnimalForTest(id)).Where(a => a is not null).GroupBy(a => Livestock.Name(EntityKind.Cattle, a!.Value.Variant)).Select(g => $"{g.Count()} {g.Key}")));

        // Der Name beim Ansehen und die Stimme
        int cow = herd.First(id => server.AnimalForTest(id) is { Variant: Livestock.Female });
        LookFrom(s, Spot(feet, 0, 0, -3), Spot(feet, 0, 1, -6));
        for (int i = 0; i < 30 && s.Player.TargetCreature != cow; i++)
        {
            server.MoveAnimalForTest(cow, Spot(feet, 0, 0, -5.6));
            await Seconds(0.1);
        }
        Note("Blick auf die Kuh: " + s.Hud.LookAtText);
        if (!s.Hud.LookAtText.StartsWith("Kuh")) Fail("Beim Ansehen steht nicht „Kuh“");
        int calls = s.Audio.PlayedCount(Sound.CallCattle);
        for (int i = 0; i < 400 && s.Audio.PlayedCount(Sound.CallCattle) == calls; i++) await Seconds(0.1);
        if (s.Audio.PlayedCount(Sound.CallCattle) == calls) Fail("In 40 s hat kein Rind gemuht");
        else Note("Die Herde muht.");
        foreach (int id in herd) server.RemoveCreatureForTest(id);
        LookFrom(s, Spot(feet, 0, 0, 0), Spot(feet, 0, 1.6, -9));
        await Seconds(0.4);
    }

    private async Task Halter(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        await CattleMeadow(s, feet);
        HarnessMsg? Seen(int id) => s.Client.Entities.GetValueOrDefault(id)?.Harness;
        async Task Click(bool shift = false)
        {
            if (shift) Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Key.Shift, Keycode = Key.Shift, ShiftPressed = true, Pressed = true });
            await Seconds(0.1);
            RightMouse(true);
            await Seconds(0.08);
            RightMouse(false);
            if (shift) Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Key.Shift, Keycode = Key.Shift, Pressed = false });
            await Seconds(0.25);
        }
        async Task FaceAnimal(int id)
        {
            for (int i = 0; i < 20 && s.Player.TargetCreature != id; i++)
            {
                var at = s.Client.Entities[id].Position;
                LookFrom(s, s.Player.WorldPosition, at + new Vec3d(0, 0.95, 0));
                await Seconds(0.1);
            }
            if (s.Player.TargetCreature != id) Fail("Das Tier ist nicht im Fadenkreuz");
        }

        // Anlegen mit der rechten Maustaste
        await HandTo(s, 0, new ItemStack(ItemIds.Halter, 1));
        int cow = server.SpawnAnimalForTest(EntityKind.Cattle, Livestock.Female, Spot(feet, 0, 0, -3.4), generation: 3);
        await Until(() => s.Client.Entities.ContainsKey(cow), 4, "Kuh da");
        LookFrom(s, Spot(feet, 0, 0, 0), Spot(feet, 0, 0.9, -3.4));
        await Seconds(0.5);
        await FaceAnimal(cow);
        await Click();
        await Until(() => Seen(cow) is { On: true } h && h.LedBy == s.Client.PlayerId, 3, "Halfter angelegt, die Kuh hängt am Seil");
        await Seconds(0.4);
        void RingAtHead(string when)
        {
            // der Ring hängt unter dem Kinn: in Kopfhöhe oder tiefer und höchstens zwei Blöcke vor den Füßen
            var off = (s.Entities.HalterRing(cow) ?? new Vec3d(0, 1e6, 0)) - s.Client.Entities[cow].Position;
            Note($"Ring am Halfter {when}: ({off.X:0.00}, {off.Y:0.00}, {off.Z:0.00}) ab den Füßen, Seile {s.Entities.LeadCount}");
            if (off.Y is < 0 or > 1.5 || Math.Sqrt(off.X * off.X + off.Z * off.Z) is < 0.6 or > 2) Fail("Der Ring sitzt nicht am Kopf");
            if (s.Entities.LeadCount != 1) Fail("Das Seil ist nicht zu sehen");
        }
        RingAtHead("nach dem Anlegen");
        await FaceAnimal(cow);
        Note("Blick auf die Kuh: " + s.Hud.LookAtText);
        if (!s.Hud.LookAtText.Contains("Kuh") || !s.Hud.LookAtText.Contains("Halfter")) Fail("Name oder Halfter fehlt beim Ansehen");
        await Seconds(0.3);
        Shot("halfter_1_angelegt");

        // Führen: zwölf Blöcke weit, die Kuh kommt nach
        for (double z = 0; z <= 4; z += 0.12)
        {
            LookFrom(s, Spot(feet, z * 1.6, 0, z), s.Client.Entities[cow].Position + new Vec3d(0, 1.0, 0));
            await Seconds(0.045);
        }
        Shot("halfter_2_im_gehen");
        await Seconds(1.2);
        LookFrom(s, s.Player.WorldPosition, s.Client.Entities[cow].Position + new Vec3d(0, 0.9, 0));
        await Seconds(0.5);
        Shot("halfter_3_aus_spielersicht");
        RingAtHead("beim Führen");
        double apart = (s.Client.Entities[cow].Position - s.Player.WorldPosition).Length;
        Note($"Die Kuh steht {apart:0.0} Blöcke hinter dem Spieler");
        if (apart > Draft.LeadFollow + 1.2) Fail("Die Kuh kommt nicht nach");

        // Stehen lassen, wieder nehmen, mit Umschalt abnehmen
        server.ClearInventoryForTest("Probe");
        await Until(() => s.Client.Inventory[0].IsEmpty, 3, "Hand leer");
        await FaceAnimal(cow);
        await Click();
        await Until(() => Seen(cow) is { LedBy: 0 }, 3, "losgelassen");
        await Seconds(0.2);
        if (s.Entities.LeadCount != 0) Fail("Das Seil hängt noch");
        await FaceAnimal(cow);
        await Click(shift: true);
        await Until(() => Seen(cow) is null && s.Client.Inventory.CountOf(ItemIds.Halter) == 1, 3, "Halfter abgenommen und eingesteckt");
        await Seconds(0.3);
        if (s.Entities.HalterRing(cow) is not null) Fail("Das Halfter ist noch am Kopf zu sehen");
        server.RemoveCreatureForTest(cow);
        server.ClearInventoryForTest("Probe");

        // Ein Mitspieler führt sie über die Wiese: das Seil von der Seite
        using var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10));
        void PollBernd() => bernd.Poll(_ => { });
        GetTree().ProcessFrame += PollBernd;
        try
        {
            await Until(() => s.Others.Count == 1, 5, "Bernd ist zu sehen");
            LookFrom(s, Spot(feet, 0, 0, 0), Spot(feet, 0, 0.9, -5));
            var from = bernd.StartPosition;
            async Task Walk(Vec3d to, double yaw, int steps)
            {
                var start = from;
                for (int k = 1; k <= steps; k++)
                {
                    bernd.SendMove(from = start + (to - start) * (k / (double)steps), (float)yaw, 0);
                    await Seconds(0.05);
                }
            }
            await Walk(Spot(feet, -2.4, 0, -5), -Math.PI / 2, 12);
            int led = server.SpawnAnimalForTest(EntityKind.Cattle, Livestock.Female, Spot(feet, -5.0, 0, -5.1), generation: 3);
            server.HarnessForTest(led);
            await Until(() => Seen(led) is { On: true } && bernd.Entities.ContainsKey(led), 4, "Halfter sitzt");
            bernd.UseEntity(led);
            await Until(() => Seen(led)?.LedBy == bernd.PlayerId, 4, "Bernd führt sie");
            await Walk(Spot(feet, 1.7, 0, -5), -Math.PI / 2, 46);
            Shot("halfter_4_gefuehrt_von_der_seite");
            await Seconds(1.2);
            Shot("halfter_5_beide_stehen");
            LookFrom(s, Spot(feet, 1.5, 0, -1.6), s.Client.Entities[led].Position + new Vec3d(1.1, 1.0, 0));
            await Seconds(0.6);
            Shot("halfter_6_nah");
            Note("Blick auf die geführte Kuh: Zustand „" + Draft.HarnessText(Seen(led), s.Client.PlayerId) + "“");
            // Dicht beieinander liegt das Seil am Boden: eben, über eine Stufe und am Hang; jedes Mal nachmessen, ob es wirklich zu sehen ist
            foreach (var (name, rise) in new[] { ("halfter_7_seil_am_boden", 0), ("halfter_8_seil_auf_der_stufe", 1), ("halfter_9_seil_am_hang", 2) })
            {
                await Walk(Spot(feet, 1.7, rise, -5), -Math.PI / 2, 12);
                var steps = new List<(BlockPos, ushort)>();
                for (int a = 1; a <= 6; a++)
                for (int z = -7; z <= -3; z++)
                for (int up = 0; up < Math.Min(a, rise); up++) steps.Add((feet.Offset(a, up, z), up == Math.Min(a, rise) - 1 ? Soil.Grass(2) : Soil.Dirt(2)));
                for (int up = 0; up < rise; up++) steps.Add((feet.Offset(1, up, -2), BlockIds.Stone)); // auch der Betrachter steht höher, sonst sieht er die obere Stufe nicht
                server.SetBlocks([.. steps]);
                await Until(() => rise == 0 || s.Client.World.GetBlock(feet.Offset(1, rise - 1, -2)) == BlockIds.Stone, 3, "Stufen stehen");
                LookFrom(s, Spot(feet, 0.9, rise, -2.0), Spot(feet, 0.6, 0.2 + rise * 0.5, -5));
                for (int i = 0; i < 6; i++)
                {
                    server.MoveAnimalForTest(led, Spot(feet, -0.9, 0, -4.95));
                    await Seconds(0.15);
                }
                Shot(name);
                await LeadOnGround(s, led, name);
            }
            server.RemoveCreatureForTest(led);
            var flat = new List<(BlockPos, ushort)>();
            for (int a = 1; a <= 6; a++)
            for (int z = -7; z <= -2; z++)
            for (int up = 0; up < 2; up++) flat.Add((feet.Offset(a, up, z), BlockIds.Air));
            server.SetBlocks([.. flat]);
        }
        finally
        {
            GetTree().ProcessFrame -= PollBernd;
        }

        // Alle Arten, die eines tragen
        int x = 0;
        foreach (var (kind, variant) in new[] { (EntityKind.Pig, Livestock.Male), (EntityKind.Goat, Livestock.Male), (EntityKind.Sheep, Livestock.Female), (EntityKind.Cattle, Livestock.Male) })
        {
            int id = server.SpawnAnimalForTest(kind, variant, Spot(feet, new[] { -2.4, -0.9, 0.5, 2.6 }[x], 0, new[] { -3.2, -3, -3.2, -4.2 }[x]), generation: 3);
            server.HarnessForTest(id);
            x++;
        }
        LookFrom(s, Spot(feet, 0, 0, 0), Spot(feet, 0.2, 0.7, -3.4));
        await Seconds(0.9);
        Shot("halfter_10_alle_arten");
        server.RemoveCreaturesNearForTest(Spot(feet, 0, 0, -4), 30);
        LookFrom(s, Spot(feet, 0, 0, 0), Spot(feet, 0, 1.6, -9));
        await Seconds(0.4);
    }

    /// <summary>
    /// Liegt das Führseil dieses Tiers über der gezeichneten Bodenfläche? Zweimal gemessen: jeder Punkt der Linie, auch zwischen den Ecken, gegen die
    /// Oberkante der Blöcke; und im Bild, einmal mit und einmal ohne Seil: Wo sich nichts ändert, verdeckt es etwas.
    /// </summary>
    private async Task LeadOnGround(GameSession s, int animal, string what)
    {
        var path = s.Entities.LeadShown(animal);
        if (path.Count < 2)
        {
            Fail($"{what}: kein Seil gezeichnet");
            return;
        }
        double deepest = 1e9;
        var lying = new List<Vec3d>();
        for (int i = 0; i + 1 < path.Count; i++)
        for (int k = 0; k < 10; k++)
        {
            var p = path[i] + (path[i + 1] - path[i]) * (k / 10.0);
            int x = (int)Math.Floor(p.X), z = (int)Math.Floor(p.Z), y = (int)Math.Floor(p.Y) + 3;
            while (!BlockRegistry.IsSolid(s.Client.World.GetBlock(x, y, z))) y--;
            double over = p.Y - (y + 1);
            deepest = Math.Min(deepest, over);
            if (over < 0.05) lying.Add(p);
        }
        var camera = GetViewport().GetCamera3D();
        await Frame();
        var with = GetViewport().GetTexture().GetImage();
        s.Entities.LeadsHidden = true;
        await Frame();
        await Frame();
        var without = GetViewport().GetTexture().GetImage();
        s.Entities.LeadsHidden = false;
        int seen = 0, inFrame = 0;
        foreach (var p in lying)
        {
            var at = camera.UnprojectPosition(s.Renderer.ToLocal(p));
            int px = (int)at.X, py = (int)at.Y;
            if (px < 1 || py < 1 || px > with.GetWidth() - 2 || py > with.GetHeight() - 2) continue;
            inFrame++;
            double most = 0;
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                Color a = with.GetPixel(px + dx, py + dy), b = without.GetPixel(px + dx, py + dy);
                most = Math.Max(most, Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B));
            }
            if (most > 0.12) seen++;
        }
        Note($"{what}: tiefster Punkt der Seilmitte {deepest:0.000} über der Bodenfläche (halbe Dicke {Draft.LeadHalf:0.000}), {lying.Count} Messpunkte liegen auf, davon {seen} von {inFrame} im Bild zu sehen");
        if (deepest < Draft.LeadHalf) Fail($"{what}: Das Seil steckt im Boden");
        if (lying.Count < 10 || inFrame < lying.Count * 0.8 || seen < inFrame * 0.9) Fail($"{what}: Das liegende Seil ist nicht ganz zu sehen");
    }
}
