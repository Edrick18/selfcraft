using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Schlafen: Schlafsäcke und Betten (beide zwei Blöcke lang) stehen, bei Tag sagt der Rechtsklick „nicht müde“, nachts legt man sich hin
/// (Kamera tief, Bild wird dunkel, die Zeit läuft schneller, man hört sich hinlegen, atmen und gähnen), ein Klick weckt. Der Strohsack zerfällt
/// nach einer Nacht, der Fellschlafsack lässt sich mitnehmen, das Bett merkt sich den Wiedereinstieg nach dem Tod. Zuletzt schläft ein
/// Mitspieler (Bernd): seine Figur liegt auf dem Bett und im Schlafsack.
/// </summary>
public partial class Probe
{
    private async Task SleepAndBeds(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        var area = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int a = -3; a <= 8; a++)
        for (int sd = -4; sd <= 4; sd++)
        {
            area.Add((feet.Offset(a, -2, sd), BlockIds.Granite));
            area.Add((feet.Offset(a, -1, sd), BlockIds.Granite));
            for (int up = 0; up <= 4; up++) area.Add((feet.Offset(a, up, sd), BlockIds.Air));
        }
        server.SetBlocks([.. area]);
        var stand = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Position = stand;

        void Look(BlockPos at, double dy, Vec3d? from = null, double dx = 0)
        {
            var from_ = from ?? stand;
            double x = at.X + 0.5 + dx - from_.X, z = at.Z + 0.5 - from_.Z, y = at.Y + dy - (from_.Y + 1.62);
            s.Player.Body.Position = from_;
            s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
            s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
        }
        int Carried(ushort id) => s.Client.Inventory.CountOf(id);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        double Hour() => s.Client.Calendar.HourOfDay;
        int Heard(Sound sound) => s.Audio.PlayedCount(sound);
        async Task SetHour(int hour)
        {
            s.Client.SendChat("/zeit " + hour);
            await Until(() => Math.Abs(Hour() - hour) < 1.0 || Math.Abs(Hour() - hour) > 23, 4, $"es ist {hour} Uhr");
        }
        async Task Place(int slot, BlockPos at)
        {
            Look(at.Offset(0, -1, 0), 1.0, new Vec3d(at.X - 1.2 + 0.5, feet.Y, at.Z + 0.5));
            s.Client.SelectSlot(slot);
            await Seconds(0.3);
            await RightClickOnce(sneak: false);
            await Until(() => Sleeping.Is(At(at)), 3, "Schlafplatz gesetzt");
            // ein Bett ist zwei Blöcke lang: das Kopfteil liegt östlich vom Fußteil (der Blick geht nach Osten)
            if (Sleeping.Of(At(at)) is { HeadFirst: not 0 })
                await Until(() => Sleeping.IsHead(At(at.Offset(1, 0, 0))), 3, "Kopfteil des Bettes gesetzt");
        }

        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(BlockIds.StrawBag, 1));
        server.SetSlotForTest("Probe", 1, new ItemStack(BlockIds.FurBag, 1));
        server.SetSlotForTest("Probe", 2, new ItemStack(BlockIds.DownBag, 1));
        server.SetSlotForTest("Probe", 3, new ItemStack(BlockIds.StrawBed, 1));
        server.SetSlotForTest("Probe", 4, new ItemStack(BlockIds.FeatherBed, 1));
        server.SetSatietyForTest("Probe", 1400);
        s.Client.SendChat("/heilen");
        await Seconds(1);

        // ---------------- Strohsack: bei Tag nicht müde ----------------
        var bag = feet.Offset(3, 0, 0);
        await SetHour(12);
        await Place(0, bag);
        Look(bag, 0.2, null, 0.5); // beide Blöcke des Strohsacks im Bild
        await Seconds(0.8);
        Shot("216_strohsack");
        Note("Blickziel: " + s.Hud.LookAtText);
        await RightClickOnce(sneak: false);
        await Seconds(0.8);
        if (s.Client.Sleeping is not null) Fail("Bei Tag legt man sich hin");

        // ---------------- nachts hinlegen ----------------
        await SetHour(23);
        server.RemoveCreaturesNearForTest(stand, 40);
        int lies = Heard(Sound.Lie);
        await RightClickOnce(sneak: false);
        await Until(() => s.Client.Sleeping is not null, 4, "hingelegt");
        await Until(() => Heard(Sound.Lie) > lies, 3, "man hört sich hinlegen");
        if (s.Client.Sleeping is { } lyingOn && lyingOn.Pos != bag.Offset(1, 0, 0)) Fail("Man liegt nicht auf dem Kopfteil des Strohsacks");
        await Seconds(0.4);
        Shot("217_hingelegt");
        double darkEarly = s.Hud.SleepDarkness;
        await Until(() => s.Player.SleepBlend > 0.99, 3, "Kamera liegt");
        await Until(() => s.Hud.SleepDarkness > 0.7, 5, "Bild wird dunkel");
        Note($"Dunkel nach 0,4 s: {darkEarly:0.00}, dann {s.Hud.SleepDarkness:0.00}; Zeit läuft mit {s.Client.TimeRate:0}-fach");
        if (s.Client.TimeRate < 10) Fail("Die Zeit läuft im Schlaf nicht schneller");
        double h0 = Hour();
        await Seconds(1.5);
        double passed = (Hour() - h0 + 24) % 24;
        Note($"In 1,5 s Wirklichkeit: {passed:0.0} Spielstunden");
        if (passed < 0.15) Fail($"Zu wenig Zeit vergangen: {passed:0.0} Stunden");
        await Until(() => Heard(Sound.Slumber) > 0, 6, "man hört sich atmen");
        Shot("218_schlaeft");

        // aufstehen: ein Klick (erst loslassen, dann drücken), dabei gähnt man
        await Seconds(0.3);
        int yawns = Heard(Sound.Yawn);
        LeftButton(true);
        await Until(() => s.Client.Sleeping is null, 4, "aufgestanden");
        LeftButton(false);
        await Until(() => Heard(Sound.Yawn) > yawns, 3, "man hört sich gähnen");
        await Until(() => s.Hud.SleepDarkness < 0.1, 4, "Bild wieder hell");
        await Until(() => s.Player.SleepBlend < 0.01, 3, "Kamera steht wieder");
        if (At(bag) == BlockIds.Air) Fail("Nach einer kurzen Rast sollte der Strohsack noch liegen");
        Shot("219_aufgestanden");

        // ---------------- Strohsack zerfällt nach einer Nacht ----------------
        await SetHour(2);
        s.Player.Body.Position = stand;
        server.RemoveCreaturesNearForTest(stand, 40);
        Look(bag, 0.2);
        await Seconds(0.3);
        await RightClickOnce(sneak: false);
        await Until(() => s.Client.Sleeping is not null, 4, "wieder hingelegt");
        server.PassDaysForTest(2.0 / 24);
        await Seconds(0.6);
        LeftButton(true);
        await Until(() => s.Client.Sleeping is null, 4, "wieder aufgestanden");
        LeftButton(false);
        await Until(() => At(bag) == BlockIds.Air && At(bag.Offset(1, 0, 0)) == BlockIds.Air, 4, "Strohsack zerfallen, beide Teile");
        Shot("220_strohsack_zerfallen");

        // ---------------- Fellschlafsack: bleibt und lässt sich mitnehmen ----------------
        s.Player.Body.Position = stand;
        await Place(1, bag);
        await SetHour(2);
        server.RemoveCreaturesNearForTest(stand, 40);
        Look(bag, 0.2, stand);
        await Seconds(0.3);
        await RightClickOnce(sneak: false);
        await Until(() => s.Client.Sleeping is not null, 4, "im Fellschlafsack");
        server.PassDaysForTest(2.0 / 24);
        await Seconds(0.6);
        LeftButton(true);
        await Until(() => s.Client.Sleeping is null, 4, "aus dem Fellschlafsack aufgestanden");
        LeftButton(false);
        await Seconds(0.5);
        if (!Sleeping.Is(At(bag))) Fail("Der Fellschlafsack ist weg");
        s.Player.Body.Position = stand;
        Look(bag, 0.2);
        await Seconds(0.5);
        LeftButton(true);
        await Until(() => At(bag) == BlockIds.Air && At(bag.Offset(1, 0, 0)) == BlockIds.Air, 4, "Fellschlafsack abgebaut, beide Teile");
        LeftButton(false);
        s.Player.Body.Position = new Vec3d(bag.X + 0.5, feet.Y, bag.Z + 0.5); // hingehen und aufsammeln
        await Until(() => Carried(BlockIds.FurBag) == 1, 5, "Fellschlafsack wieder im Gepäck");

        // ---------------- die anderen Schlafplätze ----------------
        s.Player.Body.Position = stand;
        var down = feet.Offset(3, 0, -2);
        var straw = feet.Offset(3, 0, 2);
        var feather = feet.Offset(6, 0, 2);
        var bed = feet.Offset(6, 0, -2);
        await Place(2, down);
        await Place(3, bed);
        await Place(4, feather);
        await Place(0, straw);
        await SetHour(12); // am Tag sieht man die Stoffe und die Form
        var spot = new Vec3d(feet.X + 0.5 - 1.5, feet.Y, feet.Z + 0.5);
        Look(down, 0.2, spot, 0.5);
        await Seconds(0.8);
        Shot("221_daunenschlafsack");
        Look(bed, 0.4, new Vec3d(feet.X + 7.0, feet.Y, feet.Z + 1.2), 0.5);   // von der Seite, beide Blöcke des Bettes im Bild
        await Seconds(0.8);
        Shot("222_strohbett");
        Look(feather, 0.4, new Vec3d(feet.X + 7.0, feet.Y, feet.Z - 0.7), 0.5);
        await Seconds(0.8);
        Shot("223_federbett");
        Look(straw, 0.2, new Vec3d(feet.X + 1.5, feet.Y, feet.Z + 0.5), 0.5);
        await Seconds(0.8);
        Shot("224_betten_reihe");

        // ---------------- Bett: Wiedereinstieg ----------------
        await SetHour(23);
        server.RemoveCreaturesNearForTest(stand, 40);
        var at = new Vec3d(bed.X + 0.5, feet.Y, bed.Z + 1.5);
        Look(bed, 0.4, at);
        await Seconds(0.4);
        await RightClickOnce(sneak: false);
        await Until(() => s.Client.Sleeping is not null && server.SpawnBedForTest("Probe") == bed.Offset(1, 0, 0), 4, "im Strohbett (auf dem Kopfteil), Wiedereinstieg gemerkt");
        await Seconds(1.0);
        Shot("225_im_bett");
        LeftButton(true);
        await Until(() => s.Client.Sleeping is null, 4, "aus dem Bett aufgestanden");
        LeftButton(false);
        await Seconds(0.5);
        s.Player.Body.Position = stand;
        await Seconds(0.5);
        server.HurtPlayerForTest("Probe", 500);
        await Until(() => s.Client.IsDead, 4, "gestorben");
        await Seconds(0.4);
        s.Client.Respawn();
        await Until(() => !s.Client.IsDead, 4, "wieder auf");
        await Seconds(0.8);
        var risen = s.Player.WorldPosition;
        Note($"Wiederaufgestanden bei {risen.X:0.0} / {risen.Z:0.0}, Bett bei {bed.X + 0.5} / {bed.Z + 0.5} und {bed.X + 1.5}");
        if ((risen - new Vec3d(bed.X + 1.0, bed.Y, bed.Z + 0.5)).Length > 2.2) Fail("Nach dem Tod steht man nicht am Bett auf");
        Shot("226_am_bett_aufgestanden");

        // ---------------- ein Mitspieler schläft: seine Figur liegt auf dem Bett und im Schlafsack ----------------
        await SetHour(23);
        server.SetBlocks([(feet.Offset(8, 0, 3), BlockIds.Torch), (feet.Offset(5, 0, -3), BlockIds.Torch)]); // etwas Licht für die Bilder
        server.RemoveCreaturesNearForTest(stand, 40);
        using var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10));
        void PollBernd() => bernd.Poll(_ => { });
        GetTree().ProcessFrame += PollBernd;
        try
        {
            await Until(() => s.Others.Count == 1, 5, "Bernd ist zu sehen");
            async Task BerndWalksTo(Vec3d to)
            {
                var from = server.PositionForTest("Bernd")!.Value;
                int steps = Math.Max(2, (int)Math.Ceiling((to - from).Length / 0.35)); // der Server lehnt große Sprünge ab
                for (int k = 1; k <= steps; k++)
                {
                    bernd.SendMove(from + (to - from) * (k / (double)steps), -MathF.PI / 2, 0);
                    await Seconds(0.05);
                }
            }

            // im Federbett: der Kopf nach Osten auf dem Kopfteil, die Mitte des Körpers genau auf der Naht zwischen beiden Blöcken
            await BerndWalksTo(new Vec3d(feet.X + 6.5, feet.Y, feet.Z + 3.5));
            await Seconds(0.3);
            int yawnsBefore = Heard(Sound.Yawn), breathsBefore = Heard(Sound.Slumber);
            bernd.UseBlock(feather);
            await Until(() => s.Others.LyingState(bernd.PlayerId).Lying, 5, "Bernds Figur liegt");
            await Seconds(0.8);
            var (_, headTo) = s.Others.LyingState(bernd.PlayerId);
            if (headTo != 1) Fail($"Bernds Kopf zeigt nach {headTo}, nicht nach Osten");
            if (s.Others.BodyCenter(bernd.PlayerId) is not { } middle) Fail("Bernds Körper fehlt");
            else
            {
                var want = s.Renderer.ToLocal(new Vec3d(feet.X + 7.0, feet.Y + 11 / 16.0 + 0.17, feet.Z + 2.5));
                Note($"Mitte von Bernds Körper {middle.X:0.00} / {middle.Y:0.00} / {middle.Z:0.00}, erwartet {want.X:0.00} / {want.Y:0.00} / {want.Z:0.00}");
                if ((middle - want).Length() > 0.3f) Fail("Bernd liegt nicht auf dem Bett");
            }
            Look(feather, 0.8, new Vec3d(feet.X + 7.0, feet.Y, feet.Z + 4.3), 0.5);
            await Seconds(0.8);
            Shot("227_mitspieler_im_bett");
            Look(feather, 0.4, new Vec3d(feet.X + 5.4, feet.Y + 0.8, feet.Z + 4.2), 1.0); // schräg von oben, vom Fußende her
            await Seconds(0.8);
            Shot("228_mitspieler_im_bett_von_oben");
            await Until(() => Heard(Sound.Slumber) > breathsBefore, 8, "man hört Bernd atmen");

            bernd.WakeUp();
            await Until(() => !s.Others.LyingState(bernd.PlayerId).Lying, 4, "Bernds Figur steht wieder");
            if (Heard(Sound.Yawn) <= yawnsBefore) Fail("Bernd hat nicht gegähnt");

            // im Daunenschlafsack, zwei Blöcke lang
            await BerndWalksTo(new Vec3d(feet.X + 3.5, feet.Y, feet.Z - 0.2));
            await Seconds(0.3);
            bernd.UseBlock(down);
            await Until(() => s.Others.LyingState(bernd.PlayerId).Lying, 5, "Bernd liegt im Schlafsack");
            await Seconds(0.8);
            Look(down, 0.5, new Vec3d(feet.X + 4.0, feet.Y, feet.Z + 0.8), 0.5);
            await Seconds(0.8);
            Shot("229_mitspieler_im_schlafsack");
            bernd.WakeUp();
            await Until(() => !s.Others.LyingState(bernd.PlayerId).Lying, 4, "Bernd steht wieder auf");
        }
        finally
        {
            GetTree().ProcessFrame -= PollBernd;
        }
        bernd.Dispose();
        await Until(() => s.Others.Count == 0, 5, "Bernd ist gegangen");
        server.SetBlocks([(feet.Offset(8, 0, 3), BlockIds.Air), (feet.Offset(5, 0, -3), BlockIds.Air)]);

        // aufräumen: Zeit und Werte zurück
        await SetHour(12);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/satt 1500");
        server.ClearInventoryForTest("Probe");
        s.Player.Body.Position = stand;
        await Seconds(0.5);
    }
}
