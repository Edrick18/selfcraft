using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Ton: Der Probelauf läuft stumm (Ausgabe „Dummy“), gezählt wird, welcher Klang abgespielt wurde. Erst gehen über fünf Böden, dann mit
/// echten Klicks graben, setzen und eine Tür bedienen, zuletzt kommt ein Mitspieler gelaufen.
/// </summary>
public partial class Probe
{
    private async Task Noises(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        ushort[] floors = [BlockIds.Planks, BlockIds.Sand, BlockIds.Gravel, BlockIds.Dirt, BlockIds.Granite];
        var area = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int a = -22; a <= 2; a++)
        for (int sd = -2; sd <= 3; sd++)
        {
            ushort floor = a is <= 0 and > -20 ? floors[-a / 4] : BlockIds.Granite;
            area.Add((feet.Offset(a, -2, sd), BlockIds.Granite));
            area.Add((feet.Offset(a, -1, sd), floor));
            for (int up = 0; up <= 3; up++) area.Add((feet.Offset(a, up, sd), BlockIds.Air));
        }
        server.SetBlocks([.. area]);
        var stand = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Position = stand;
        s.Player.Body.Yaw = Math.PI / 2; // nach −X, die Bahn entlang
        s.Player.Body.Pitch = -0.2;
        await Seconds(1.5);

        int Count(Sound sound) => s.Audio.PlayedCount(sound);
        int[] before = [Count(Sound.StepWood), Count(Sound.StepSand), Count(Sound.StepGravel), Count(Sound.StepDirt), Count(Sound.StepStone)];

        // ---------------- Gehen ----------------
        s.Player.ProbeInput = new MoveInput(1, 0, false, false, false);
        await Until(() => s.Player.WorldPosition.X < stand.X - 20.5, 12, "Bahn entlang gegangen");
        s.Player.ProbeInput = null;
        int[] after = [Count(Sound.StepWood), Count(Sound.StepSand), Count(Sound.StepGravel), Count(Sound.StepDirt), Count(Sound.StepStone)];
        string[] names = ["Bretter", "Sand", "Kies", "Erde", "Stein"];
        for (int i = 0; i < names.Length; i++)
        {
            Note($"Schritte auf {names[i]}: {after[i] - before[i]}");
            if (after[i] - before[i] < 1) Fail("kein Schritt auf " + names[i]);
        }

        // ---------------- Graben, Setzen, Tür ----------------
        s.Player.Body.Position = stand;
        var dirt = feet.Offset(-1, 0, 0);
        var spot = feet.Offset(-2, 0, 2);
        var door = feet.Offset(-2, 0, -1);
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(BlockIds.Planks, 4));
        server.SetSlotForTest("Probe", 1, new ItemStack(BlockIds.WoodDoor, 1));
        server.SetBlocks((dirt, BlockIds.Dirt));
        await Seconds(1);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        void Look(BlockPos at, double dy)
        {
            double x = at.X + 0.5 - stand.X, z = at.Z + 0.5 - stand.Z, y = at.Y + dy - (stand.Y + 1.62);
            s.Player.Body.Position = stand;
            s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
            s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
        }

        s.Client.SelectSlot(8);
        Look(dirt, 0.5);
        await Seconds(0.3);
        int knocks = Count(Sound.StepDirt), breaks = Count(Sound.BreakDirt), pickups = Count(Sound.Pickup);
        LeftButton(true);
        try
        {
            await Until(() => At(dirt) == BlockIds.Air, 8, "Erde abgegraben");
        }
        finally { LeftButton(false); }
        await Until(() => Count(Sound.Pickup) > pickups, 4, "Erde aufgesammelt");
        Note($"Graben: {Count(Sound.StepDirt) - knocks}-mal geklopft, {Count(Sound.BreakDirt) - breaks}-mal zerbrochen, aufgesammelt");
        if (Count(Sound.StepDirt) - knocks < 1 || Count(Sound.BreakDirt) - breaks != 1) Fail("Graben klingt nicht wie erwartet");

        s.Client.SelectSlot(0);
        Look(spot, 0);
        await Seconds(0.4);
        int placed = Count(Sound.PlaceWood);
        await RightClickOnce(sneak: false);
        await Until(() => At(spot) == BlockIds.Planks && Count(Sound.PlaceWood) > placed, 4, "Bretter gesetzt und gehört");

        s.Client.SelectSlot(1);
        Look(door, 0);
        await Seconds(0.4);
        await RightClickOnce(sneak: false);
        await Until(() => Doors.IsDoor(At(door)), 4, "Tür gesetzt");
        s.Client.SelectSlot(8);
        Look(door, 0.9);
        await Seconds(0.4);
        await RightClickOnce(sneak: false);
        await Until(() => Count(Sound.DoorOpen) > 0, 4, "Tür geht auf");
        await Seconds(0.4);
        await RightClickOnce(sneak: false);
        await Until(() => Count(Sound.DoorClose) > 0, 4, "Tür fällt zu");

        // ---------------- Ein Mitspieler kommt gelaufen ----------------
        using var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10));
        void PollBernd() => bernd.Poll(_ => { });
        GetTree().ProcessFrame += PollBernd;
        try
        {
            await Until(() => s.Others.Count == 1, 5, "Bernd ist da");
            s.Player.Body.Position = stand;
            await Seconds(0.5);
            int steps = Count(Sound.StepWood) + Count(Sound.StepSand) + Count(Sound.StepStone);
            var from = new Vec3d(feet.X + 1.5, feet.Y, feet.Z + 1.5); // auf der Bahn: Vom Startpunkt aus liefe er schräg durch die Luft, wenn sie tiefer liegt
            var to = new Vec3d(feet.X - 8.5, feet.Y, feet.Z + 1.5);
            for (int k = 1; k <= 60; k++)
            {
                bernd.SendMove(from + (to - from) * (k / 60.0), 0, 0);
                await Seconds(0.05);
            }
            await Seconds(0.5);
            int heard = Count(Sound.StepWood) + Count(Sound.StepSand) + Count(Sound.StepStone) - steps;
            Note($"Schritte eines Mitspielers: {heard}");
            if (heard < 2) Fail("Mitspieler nicht gehört");
        }
        finally { GetTree().ProcessFrame -= PollBernd; }

        await NatureNoises(s, stand, feet);
        await LivingNoises(s, stand, feet);

        // ---------------- Lautstärke ----------------
        s.SetPaused(true);
        s.Pause.OpenSettings().ShowTab(Core.Client.OptionTab.Sound);
        await Seconds(0.5);
        Shot("142_pause_lautstaerke");
        s.SetPaused(false);
        await MeasureFps("Nach den Klängen", 2, _ => { });
    }

    /// <summary>Ton, Teil 4: Tierstimmen, ein Treffer, Bienen und Essen.</summary>
    private async Task LivingNoises(GameSession s, Vec3d stand, BlockPos feet)
    {
        var server = s.Server!;
        int Count(Sound sound) => s.Audio.PlayedCount(sound);
        await Until(() => s.Player.WorldPosition.Y > stand.Y - 2, 5, "wieder oben");
        Sound[] voices = [Sound.CallSheep, Sound.CallChicken, Sound.CallPig];
        int[] before = [Count(voices[0]), Count(voices[1]), Count(voices[2])];
        server.SetBlocks((feet.Offset(-3, -1, -2), BlockIds.Granite), (feet.Offset(-3, 0, -2), BlockIds.SkepBees));
        server.SpawnAnimalForTest(Selfcraft.Core.Entities.EntityKind.Sheep, Selfcraft.Core.Entities.Livestock.Female, feet.Offset(-5, 0, 0).Center);
        server.SpawnAnimalForTest(Selfcraft.Core.Entities.EntityKind.Pig, Selfcraft.Core.Entities.Livestock.Male, feet.Offset(-6, 0, 2).Center);
        int hen = server.SpawnChickenForTest(feet.Offset(-2, 0, 0).Center, Selfcraft.Core.Entities.Livestock.Female);
        await Until(() => s.Audio.Looping.Contains(Sound.LoopBees), 5, "die Bienen summen");
        await Until(() => voices.Select((v, i) => Count(v) - before[i]).All(n => n > 0), 25, "Schaf, Huhn und Schwein melden sich");

        int hits = Count(Sound.Hit);
        // Das Huhn ist in den bis zu 25 s davor weggelaufen und läge sonst außer Reichweite: neben den Spieler stellen
        server.MoveAnimalForTest(hen, s.Player.WorldPosition + new Vec3d(0.3, 0, 0));
        await Seconds(0.2);
        s.Client.Attack(hen);
        await Until(() => Count(Sound.Hit) > hits, 4, "Treffer am Huhn");

        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.Berries, 3));
        s.Client.SendChat("/satt 200");
        s.Client.SelectSlot(0);
        await Until(() => s.Client.Inventory[0].Id == ItemIds.Berries && s.Client.Stats is { Satiety: < 300 }, 5, "hungrig mit Beeren");
        int bites = Count(Sound.Eat);
        s.Client.Eat();
        await Until(() => Count(Sound.Eat) > bites, 4, "Kauen");
        Note($"Tiere: {string.Join(", ", voices.Select((v, i) => $"{v} {Count(v) - before[i]}"))}, Treffer {Count(Sound.Hit) - hits}, Kauen {Count(Sound.Eat) - bites}");
    }

    /// <summary>Ton, Teil 3: Feuer, fließendes Wasser, Anzünden, Regen, Wind, Donner, Höhle und unter Wasser.</summary>
    private async Task NatureNoises(GameSession s, Vec3d stand, BlockPos feet)
    {
        var server = s.Server!;
        int Count(Sound sound) => s.Audio.PlayedCount(sound);
        bool Loops(Sound sound) => s.Audio.Looping.Contains(sound);
        var fire = feet.Offset(-2, 0, -2);
        var torch = feet.Offset(-2, 0, 1);
        var spring = feet.Offset(-4, -1, 2);

        s.Player.Body.Position = stand;
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(BlockIds.TorchUnlit, 1));
        server.SetBlocks((fire.Offset(0, -1, 0), BlockIds.Granite), (fire, BlockIds.CampfireLit), (torch.Offset(0, -1, 0), BlockIds.Granite), (torch, BlockIds.Torch),
            (spring, BlockIds.Water), (spring.Offset(-1, 0, 0), BlockIds.WaterFlow1), (spring.Offset(-2, 0, 0), (ushort)(BlockIds.WaterFlow1 + 1)));
        await Until(() => Loops(Sound.LoopFire), 5, "Feuer prasselt");
        await Until(() => Loops(Sound.LoopStream), 5, "Bach plätschert");

        // Anzünden: die kalte Fackel an die brennende halten
        s.Client.SelectSlot(0);
        double x = torch.X + 0.5 - stand.X, z = torch.Z + 0.5 - stand.Z, y = torch.Y + 0.5 - (stand.Y + 1.62);
        s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
        s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
        await Seconds(0.4);
        int strikes = Count(Sound.FlintStrike), lit = Count(Sound.Ignite);
        Godot.Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = true });
        try
        {
            await Until(() => Count(Sound.Ignite) > lit, 8, "Fackel entflammt");
        }
        finally { Godot.Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = false }); }
        Note($"Anzünden: {Count(Sound.FlintStrike) - strikes} Funken, {Count(Sound.Ignite) - lit}-mal entflammt");

        s.Client.SendChat("/zeit 12");
        s.Client.SendChat("/wetter klar");
        await Seconds(1);
        var head = (s.Player.WorldPosition + new Vec3d(0, 1.6, 0)).ToBlockPos();
        Note($"Draußen: Himmelslicht {Selfcraft.Core.World.LightRegion.At(s.Client.World, head.X, head.Y, head.Z).Sky}, Dach {s.Weather.Sheltered}, Wind {s.Audio.BedLevel(Sound.LoopWind):0.00}, Höhe {head.Y}");
        await Until(() => s.Audio.BedLevel(Sound.LoopWind) > 0.05f, 6, "Wind, auch unter dem Baum");
        int thunder = Count(Sound.Thunder) + Count(Sound.ThunderFar); // rollt schon einer, bleibt der nächste stumm (ThunderPace)
        s.Client.SendChat("/wetter gewitter");
        await Until(() => s.Audio.BedLevel(Sound.LoopRain) > 0.4f, 20, "Regen rauscht");
        s.Weather.Strike(GetViewport().GetCamera3D().GlobalPosition);
        await Until(() => Count(Sound.Thunder) + Count(Sound.ThunderFar) > thunder, 3, "Donner nach dem Blitz");

        // Höhle: ein Raum weit unten
        var room = new BlockPos(feet.X, 30, feet.Z);
        var dug = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int a = -5; a <= 5; a++)
        for (int b = -5; b <= 5; b++)
        for (int up = -2; up <= 4; up++)
            dug.Add((room.Offset(a, up, b), up < 0 || up == 4 || System.Math.Abs(a) == 5 || System.Math.Abs(b) == 5 ? BlockIds.Granite : BlockIds.Air));
        server.SetBlocks([.. dug]);
        await Seconds(0.5);
        s.Client.SendChat(FormattableString.Invariant($"/tp {room.X + 0.5} {room.Y} {room.Z + 0.5}"));
        int drips = Count(Sound.Drip);
        await Seconds(1.5);
        var below = (s.Player.WorldPosition + new Vec3d(0, 1.6, 0)).ToBlockPos();
        Note($"Höhle: Himmelslicht {Selfcraft.Core.World.LightRegion.At(s.Client.World, below.X, below.Y, below.Z).Sky}, Dach {s.Weather.Sheltered} ({s.Weather.Roof:0} hoch), Höhe {below.Y}, Tropfen {Count(Sound.Drip) - drips}");
        await Until(() => Count(Sound.Drip) > drips, 14, "es tropft in der Höhle");
        await Until(() => s.Audio.BedLevel(Sound.LoopWind) == 0 && s.Audio.BedLevel(Sound.LoopRain) == 0, 5, "Wind und Regen sind unten still");

        // Unter Wasser: ein Becken um den Kopf
        var pool = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int a = -1; a <= 1; a++)
        for (int b = -1; b <= 1; b++)
        for (int up = 0; up <= 3; up++)
            pool.Add((room.Offset(a, up, b), BlockIds.Water));
        server.SetBlocks([.. pool]);
        await Until(() => s.Audio.BedLevel(Sound.LoopUnder) > 0.5f, 8, "dumpf unter Wasser");
        Note("Dauerklänge zuletzt: " + string.Join(", ", s.Audio.Looping));
        s.Client.SendChat("/wetter natur");
        s.Client.SendChat(FormattableString.Invariant($"/tp {stand.X} {stand.Y} {stand.Z}"));
        s.Player.Body.Position = stand;
        await Seconds(1.5);
    }
}
