using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Selfcraft.Game.Audio;
using Selfcraft.Game.Player;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game;

/// <summary>
/// Paket Music: <c>MusicThings</c> Blöcke von allen Seiten, Symbole, Hand und Boden, <c>MusicPlaying</c> jedes Instrument bei einem Mitspieler und in der eigenen Sicht, Fenster und Klaviatur
/// mit echten Tasten, <c>MusicDecks</c> Plattenspieler und Glocke in Bewegung, <c>MusicBook</c> Lexikon und Fenster in allen Größen, <c>MusicSamples</c> je Instrument eine Hörprobe als WAV.
/// </summary>
public partial class Probe
{
    partial void MusicSteps(List<(string Step, Func<GameSession, Task> Run)> steps)
    {
        if (Only is null) return;
        steps.Add(("MusicThings", MusicThings));
        steps.Add(("MusicPlaying", MusicPlaying));
        steps.Add(("MusicDecks", MusicDecks));
        steps.Add(("MusicBook", MusicBook));
        steps.Add(("MusicSamples", MusicSamples));
    }

    private sealed class BandMate : IDisposable
    {
        private readonly Probe _probe;
        private readonly GameSession _s;
        private readonly string _name;
        public GameClient Client { get; }

        public BandMate(Probe probe, GameSession s, string name)
        {
            (_probe, _s, _name) = (probe, s, name);
            Client = GameClient.Connect("127.0.0.1", s.Server!.Port, name, TimeSpan.FromSeconds(10));
            probe.GetTree().ProcessFrame += Poll;
        }

        private void Poll() => Client.Poll(_ => { });

        public async Task Stand(Vec3d at, float yaw)
        {
            _s.Server!.WalkForTest(_name, at);
            for (int i = 0; i < 6; i++) { Client.SendMove(at, yaw, 0); await _probe.Seconds(0.1); }
        }

        public async Task Hold(ushort item)
        {
            _s.Server!.SetSlotForTest(_name, 0, item == 0 ? ItemStack.Empty : new ItemStack(item, 1));
            Client.SelectSlot(0);
            await _probe.HouseWaits(() => Client.Inventory.SelectedStack.Id == item, $"{_name} hält {item} nicht");
        }

        public void Dispose()
        {
            _probe.GetTree().ProcessFrame -= Poll;
            Client.Dispose();
        }
    }

    private static byte MusicPiece(string key) => (byte)Array.FindIndex(Scores.All, p => p.Key == key);

    private static void MusicKey(Key key, bool down) =>
        Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = key, Keycode = key, Pressed = down });

    private static List<ItemStack> MusicItems() =>
        [.. ItemCatalog.Listed.Where(d => MusicIds.IsItem(d.Id) || MusicIds.Is(d.Id)).Select(d => new ItemStack(d.Id, 1)), new ItemStack(MusicIds.OwnDisc, 1)];

    private async Task MusicThings(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 48, 11, 5);
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        var put = new List<(BlockPos, ushort)>();
        void Add(MusicPart part, int x, int up = 0, int z = 0, int facing = 0) => put.AddRange(MusicIds.CellsOf(At(x, up, z), part, facing));
        Add(MusicPart.Harp, -8);
        Add(MusicPart.BassDrum, -5);
        Add(MusicPart.Piano, -2);
        put.Add((At(-2, 0, 1), MusicIds.Make(MusicPart.StoolToRight, 0)));
        put.Add((At(-8, 0, 1), MusicIds.Make(MusicPart.StoolNear, 0)));
        put.Add((At(1, 0, 1), MusicIds.Make(MusicPart.Stool, 0)));
        Add(MusicPart.Gramophone, 2);
        Add(MusicPart.RecordPlayer, 4);
        Add(MusicPart.TowerBell, 7, 2);
        put.Add((At(7, 1), MusicIds.Make(MusicPart.BellRope, 0)));
        put.Add((At(7), MusicIds.Make(MusicPart.RopeEnd, 0)));
        await ClutterSet(s, put, "Dinge");
        foreach (var (x, disc) in new[] { (2, MusicIds.Disc(Tune.Morning)), (4, MusicIds.Disc(Tune.Night)) }) server.PutInContainerForTest(At(x), 0, new ItemStack(disc, 1));
        await Seconds(1);
        await FurnishShot(s, Eye(-3.5, 2, 6), Eye(-3.5, 0.7, 0.5), "alles_links", 62);
        await FurnishShot(s, Eye(4.5, 2, 6), Eye(4.5, 1, 0.5), "alles_rechts", 62);
        foreach (var (name, x, up, far, high) in new[] { ("harfe", -7.5, 0.9, 2.7, 1.4), ("basstrommel", -4.5, 0.5, 2.0, 1.1), ("klavier", -1.0, 0.75, 2.9, 1.6), ("grammophon", 2.5, 0.5, 1.7, 1.0), ("plattenspieler", 4.5, 0.25, 1.5, 0.9), ("glocke", 7.5, 2.8, 2.5, 2.6) })
        {
            await FurnishShot(s, Eye(x + 0.15, high, 0.5 + far), Eye(x, up, 0.5), name + "_vorn", 46, 0.4);
            await FurnishShot(s, Eye(x - far * 0.72, high + 0.3, 0.5 + far * 0.72), Eye(x, up, 0.5), name + "_links", 46, 0.3);
            await FurnishShot(s, Eye(x + far * 0.72, high + 0.3, 0.5 + far * 0.72), Eye(x, up, 0.5), name + "_rechts", 46, 0.3);
        }
        await FurnishShot(s, Eye(-1, 1.55, 1.25), Eye(-1, 0.75, 0.6), "klavier_tasten", 50, 0.3);
        await FurnishShot(s, Eye(2.5, 1.25, 1.3), Eye(2.5, 0.35, 0.45), "grammophon_oben", 48, 0.3);
        await FurnishShot(s, Eye(4.5, 1.15, 1.2), Eye(4.5, 0.2, 0.45), "plattenspieler_oben", 48, 0.3);

        // Symbole, Hand, Boden
        s.Hud.Visible = true;
        var items = MusicItems();
        static int Place(int i) => i < 10 ? i : i + 4;
        for (int page = 0; page * 24 < items.Count; page++)
        {
            server.ClearInventoryForTest("Probe");
            var part = items.Skip(page * 24).Take(24).ToList();
            for (int i = 0; i < part.Count; i++) server.SetSlotForTest("Probe", Place(i), part[i]);
            await Until(() => s.Client.Inventory[Place(part.Count - 1)].Id == part[^1].Id, 5, "im Rucksack");
            s.SetInventoryOpen(true);
            await Seconds(1.2);
            Shot($"symbole_{page}");
            s.SetInventoryOpen(false);
            await Seconds(0.3);
        }
        foreach (var stack in items.Where(i => !MusicIds.IsTuneDisc(i.Id) || i.Id == MusicIds.DiscFirst))
        {
            await KilnHeld(s, stack);
            await Seconds(0.3);
            Shot($"hand_{ItemRegistry.Get(stack.Id).Key}");
        }
        server.ClearInventoryForTest("Probe");
        s.Hud.Visible = false;
        for (int i = 0; i < items.Count; i++) server.DropItemForTest(Eye(-5 + i % 11 * 1.0, 0.5, 2.5 + i / 11 * 1.2), items[i]);
        await Seconds(1.5);
        await FurnishShot(s, Eye(0, 4.2, 9), Eye(0, 0, 3.8), "am_boden", 62);
        await FurnishShot(s, Eye(-3, 1.7, 6.6), Eye(-3, 0, 3.8), "am_boden_links", 60);
        await FurnishShot(s, Eye(3, 1.7, 6.6), Eye(3, 0, 3.8), "am_boden_rechts", 60);
        s.Hud.Visible = true;
    }

    private async Task MusicPlaying(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 80, 11, 5);
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        server.ClearInventoryForTest("Probe");
        var put = new List<(BlockPos, ushort)>();
        put.AddRange(MusicIds.CellsOf(At(-3), MusicPart.Piano, 0));
        put.AddRange(MusicIds.CellsOf(At(1), MusicPart.Harp, 0));
        put.AddRange(MusicIds.CellsOf(At(4), MusicPart.BassDrum, 0));
        put.Add((At(-3, 0, 1), MusicIds.Make(MusicPart.StoolToRight, 0)));
        put.Add((At(1, 0, 1), MusicIds.Make(MusicPart.StoolNear, 0)));
        await ClutterSet(s, put, "Instrumente");
        byte piece = MusicPiece("minuet_g");
        byte For(Instrument kind) => Arranger.Suits(Scores.All[piece], kind) ? piece : MusicPiece("greensleeves");
        using var bernd = new BandMate(this, s, "Bernd");
        int id = bernd.Client.PlayerId;
        await HouseWaits(() => s.Others.PlaceOf(id) is not null, "Bernd ist nicht zu sehen");

        // jedes Instrument bei Bernd, von drei Seiten
        foreach (var d in Instruments.All)
        {
            BlockPos? stands = d.Kind switch { Instrument.Piano => At(-3), Instrument.Harp => At(1), Instrument.BassDrum => At(4), _ => null };
            ushort item = d.Kind switch { Instrument.Ocarina => MusicIds.Ocarina, Instrument.Recorder => MusicIds.Recorder, Instrument.FrameDrum => MusicIds.FrameDrum, Instrument.Lute => MusicIds.Lute, _ => 0 };
            await bernd.Hold(item);
            await bernd.Stand(stands is { } block ? block.Center + new Vec3d(0, -0.49, 2.2) : Eye(-0.5, 0.01, 4), stands is null ? MathF.PI : 0);
            bernd.Client.SendContent(new PlayMsg(For(d.Kind), stands));
            await HouseWaits(() => s.Others.Plays(id) && s.Stage.Report(id) is { Mixed: true, At: > 0 }, $"{d.Name}: Bernd spielt nicht", 20);
            await Seconds(2.5);
            var (_, at, _) = s.Stage.Report(id);
            double due = s.Stage.Due(id);
            Note($"{d.Name}: Stück bei {at:0.00} s, nach der Uhr {due:0.00} s; {s.Stage.Settling(id)}");
            if (Math.Abs(at - due) > 0.05) Fail($"{d.Name}: klingt {at - due:0.00} s neben dem Takt");
            string name = "spiel_" + d.Kind.ToString().ToLowerInvariant();
            var mid = s.Others.PlaceOf(id)!.Value.Feet + new Vec3d(0, d.Seated ? 0.85 : 1.15, stands is null ? 0 : -0.3);
            double front = stands is null ? 1 : -1;
            await FurnishShot(s, mid + new Vec3d(0.5, 0.25, stands is null ? 1.7 : 2.0), mid, name + "_vorn", 48, 0.3);
            await FurnishShot(s, mid + new Vec3d(1.75, 0.2, 0.35 * front), mid, name + "_rechts", 48, 0.3);
            await FurnishShot(s, mid + new Vec3d(-1.6, 0.35, 0.8 * front), mid, name + "_links", 48, 0.3);
            bernd.Client.SendContent(new StopPlayMsg());
            await HouseWaits(() => !s.Others.Plays(id), $"{d.Name}: Bernd hört nicht auf");
            bernd.Client.StandUp(2);
            await Seconds(0.6);
        }
        await bernd.Stand(Eye(1.5, 0.01, 5), MathF.PI);

        // dasselbe in der eigenen Sicht, aus der Liste gewählt
        s.Hud.Visible = true;
        foreach (var d in Instruments.All)
        {
            BlockPos? stands = d.Kind switch { Instrument.Piano => At(-3), Instrument.Harp => At(1), Instrument.BassDrum => At(4), _ => null };
            ushort item = d.Kind switch { Instrument.Ocarina => MusicIds.Ocarina, Instrument.Recorder => MusicIds.Recorder, Instrument.FrameDrum => MusicIds.FrameDrum, Instrument.Lute => MusicIds.Lute, _ => 0 };
            await KilnHeld(s, item == 0 ? ItemStack.Empty : new ItemStack(item, 1));
            await RuinsStand(s, stands is { } block ? block.Center + new Vec3d(0, -0.49, 2.2) : Eye(-0.5, 0.01, 4.5));
            string name = "ich_" + d.Kind.ToString().ToLowerInvariant();
            s.MusicWindow.Open(d.Kind, stands);
            await Seconds(0.4);
            if (d.Kind is Instrument.Ocarina or Instrument.Piano) Shot(name + "_fenster");
            s.MusicWindow.Choose(For(d.Kind));
            await HouseWaits(() => s.Stage.Report(s.Client.PlayerId) is { Mixed: true, At: > 0.5 }, $"{d.Name}: das Stück klingt nicht", 20);
            await Seconds(1.5);
            (s.Player.Body.Pitch, s.Player.Body.Yaw) = (0.0, 0.0);
            await Seconds(0.3);
            Shot(name + "_geradeaus");
            s.Player.Body.Pitch = -0.5;
            await Seconds(0.3);
            Shot(name + "_hinunter");
            while (s.Player.View != CameraView.Outside) s.Player.CycleView();
            await Seconds(0.5);
            Shot(name + "_aussen");
            while (s.Player.View != CameraView.First) s.Player.CycleView();
            s.Client.SendContent(new StopPlayMsg());
            await HouseWaits(() => s.Stage.Playing(s.Client.PlayerId) is null, $"{d.Name}: hört nicht auf");
            s.Client.StandUp(2);
            await Seconds(0.5);
            s.Player.Body.Pitch = 0;
        }

        // zusammen: Bernd spielt Flöte, ich setze mit der Laute ein
        await bernd.Hold(MusicIds.Recorder);
        await bernd.Stand(Eye(1.5, 0.01, 2.5), MathF.PI);
        bernd.Client.SendContent(new PlayMsg(piece, null));
        await HouseWaits(() => s.Others.Plays(id), "Bernd spielt nicht");
        await Seconds(3);
        await KilnHeld(s, new ItemStack(MusicIds.Lute, 1));
        await RuinsStand(s, Eye(-0.5, 0.01, 4.5));
        s.MusicWindow.Open(Instrument.Lute, null);
        await Seconds(0.5);
        if (s.MusicWindow.Band != piece) Fail("Das Fenster bietet kein Mitspielen an");
        Shot("mitspielen_fenster");
        s.MusicWindow.Choose(piece);
        await HouseWaits(() => s.Stage.Report(s.Client.PlayerId) is { Mixed: true, At: > 0.5 }, "Ich spiele nicht mit", 20);
        await Seconds(2);
        double apart = s.Stage.Report(s.Client.PlayerId).At - s.Stage.Report(id).At;
        Note($"Zu zweit: {apart * 1000:0} ms auseinander; {s.Stage.Settling(s.Client.PlayerId)}");
        if (Math.Abs(apart) > 0.03) Fail($"Zu zweit: {apart * 1000:0} ms auseinander");
        if (s.Tunes.Quiet?.Invoke() != true) Fail("Die Hintergrundmusik schweigt nicht");
        while (s.Player.View != CameraView.Outside) s.Player.CycleView();
        await Seconds(0.6);
        Shot("zu_zweit");
        while (s.Player.View != CameraView.First) s.Player.CycleView();
        s.Client.SendContent(new StopPlayMsg());
        bernd.Client.SendContent(new StopPlayMsg());
        await HouseWaits(() => !s.Others.Plays(id) && s.Stage.Playing(s.Client.PlayerId) is null, "beide fertig");

        // freies Spiel mit echten Tasten
        foreach (var (kind, item) in new[] { (Instrument.Lute, MusicIds.Lute), (Instrument.Ocarina, MusicIds.Ocarina), (Instrument.FrameDrum, MusicIds.FrameDrum) })
        {
            await KilnHeld(s, new ItemStack(item, 1));
            s.MusicWindow.Open(kind, null);
            await Seconds(1.2);
            s.MusicWindow.Choose(PlayMsg.Free);
            await HouseWaits(() => s.NoteBar.IsOpen, "Die Klaviatur kommt nicht");
            await Seconds(0.4);
            int before = s.Audio.PlayedCount(Sound.ToneLute);
            foreach (var key in kind == Instrument.FrameDrum ? [Key.Z, Key.X] : new[] { Key.Q, Key.E, Key.T })
            {
                MusicKey(key, true);
                await Seconds(0.25);
                if (s.NoteBar.Down.Count == 0) Fail($"{kind}: die Taste {key} spielt nicht");
                if (key is Key.E or Key.X) { await Seconds(0.15); Shot($"tasten_{kind.ToString().ToLowerInvariant()}"); }
                if (s.Stage.Report(s.Client.PlayerId).Voices == 0) Fail($"{kind}: es klingt nichts");
                MusicKey(key, false);
                await Seconds(0.1);
            }
            if (s.NoteBar.Down.Count > 0) Fail($"{kind}: eine Taste hängt");
            MusicKey(Key.Right, true);
            MusicKey(Key.Right, false);
            await Seconds(0.3);
            if (kind == Instrument.Lute && s.NoteBar.Base != 60) Fail($"Oktave höher: Grundton {s.NoteBar.Base}");
            MusicKey(Key.Escape, true);
            MusicKey(Key.Escape, false);
            await HouseWaits(() => !s.NoteBar.IsOpen && s.Stage.Playing(s.Client.PlayerId) is null, "Esc beendet das freie Spiel nicht");
            await Seconds(0.4);
            if (!s.Hud.BarsShown) Fail("Die Schnellleiste kommt nicht zurück");
        }

        // Bernd spielt frei, und man hört es hier
        await bernd.Hold(MusicIds.Ocarina);
        bernd.Client.SendContent(new PlayMsg(PlayMsg.Free, null));
        await HouseWaits(() => s.Others.Plays(id), "Bernd spielt nicht frei");
        await Seconds(1);
        for (uint i = 0; i < 6; i++)
        {
            byte note = (byte)(72 + i * 2);
            bernd.Client.SendContent(new StrokesMsg(0, [new(1000 + i * 250, note, 90)]));
            await Seconds(0.2);
            if (s.Stage.Report(id).Voices == 0) Fail($"Bernds Ton {note} ist nicht zu hören");
            bernd.Client.SendContent(new StrokesMsg(0, [new(1200 + i * 250, note, 0)]));
            await Seconds(0.05);
        }
        await Seconds(0.8);
        if (s.Stage.Report(id).Voices != 0) Fail("Bernds letzter Ton hängt");
    }

    private async Task MusicDecks(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 112, 9, 5);
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        var (deck, bell) = (At(-2), At(3, 2));
        await ClutterSet(s, [(deck, MusicIds.Make(MusicPart.Gramophone, 0)), .. MusicIds.CellsOf(bell, MusicPart.TowerBell, 0), (bell.Offset(0, -1, 0), MusicIds.Make(MusicPart.BellRope, 0)),
            (bell.Offset(0, -2, 0), MusicIds.Make(MusicPart.RopeEnd, 0))], "Grammophon und Glocke");
        await RuinsStand(s, Eye(-1.5, 0.01, 3));
        server.PutInContainerForTest(deck, 0, new ItemStack(MusicIds.Disc(Tune.Evening), 1));
        await KilnHeld(s, ItemStack.Empty);
        s.Client.UseBlock(deck);
        await HouseWaits(() => s.Decks.At(deck) is { Sounding: true }, "Die Platte klingt nicht", 20);
        await Seconds(2.5);
        var d = s.Decks.At(deck)!;
        Note($"Grammophon: Platte bei {d.Seconds:0.00} s, Klang bei {d.Position:0.00} s, Tempo {d.Pace:0.00}, Feder {d.SpringLeft:0} s");
        if (Math.Abs(d.Seconds - d.Position) > 0.15) Fail("Platte und Klang laufen auseinander");
        if (s.Tunes.Quiet?.Invoke() != true) Fail("Die Hintergrundmusik schweigt nicht");
        float turned = s.MusicThings.MovesAt(deck)!.Value.Disc;
        await Seconds(0.13);
        if (s.MusicThings.MovesAt(deck)!.Value.Disc == turned) Fail("Die Platte dreht sich nicht");
        s.Hud.Visible = true;
        RuinsAim(s, s.Player.WorldPosition, deck.Center + new Vec3d(0, -0.2, 0));
        await Seconds(0.4);
        Shot("grammophon_blick");
        s.Hud.Visible = false;
        await FurnishShot(s, Eye(-1.5, 1.3, 1.5), Eye(-1.5, 0.4, 0.45), "grammophon_laeuft", 48, 0.3);
        for (int i = 0; i < 4; i++) { s.Client.UseBlock(deck); await Seconds(0.3); }
        await HouseWaits(() => s.Decks.At(deck) is null, "Der Arm hebt nicht ab");

        // Glocke: ein Zug, vier Augenblicke
        int rung = s.Audio.PlayedCount(Sound.TowerBell);
        s.Client.UseBlock(bell.Offset(0, -2, 0));
        await HouseWaits(() => s.Audio.PlayedCount(Sound.TowerBell) > rung, "Die Glocke schweigt");
        for (int i = 0; i < 4; i++) await FurnishShot(s, Eye(5.1, 3.0, 2.4), Eye(3.5, 2.8, 0.5), $"glocke_schwingt_{i}", 50, 0.35);
        await FurnishShot(s, Eye(5.4, 1.6, 4.2), Eye(3.5, 1.9, 0.5), "glocke_mit_seil", 55, 0.3);

        // Handglocke
        s.Hud.Visible = true;
        await KilnHeld(s, new ItemStack(MusicIds.HandBell, 1));
        int shook = s.Audio.PlayedCount(Sound.HandBell);
        s.Client.SendContent(new HandBellMsg());
        await HouseWaits(() => s.Audio.PlayedCount(Sound.HandBell) > shook, "Die Handglocke schweigt");
    }

    private async Task MusicBook(GameSession s)
    {
        foreach (string page in new MusicPack().Pages().Select(l => l.Id))
        {
            s.OpenLexicon(page);
            await Seconds(0.8);
            await InAllSizes("lexikon_" + page.Replace(':', '_'), () => null);
        }
        s.CloseLexicon();
        await KilnHeld(s, new ItemStack(MusicIds.Lute, 1));
        await Seconds(0.4);
        Shot("hinweis_laute");
        s.MusicWindow.Open(Instrument.Lute, null);
        await Seconds(1.5);
        await InAllSizes("fenster_stuecke", () => s.MusicWindow.Frame);
        s.MusicWindow.Choose(PlayMsg.Free);
        await HouseWaits(() => s.NoteBar.IsOpen, "Die Klaviatur kommt nicht");
        await InAllSizes("klaviatur", () => null);
        var window = GetViewport().GetVisibleRect();
        if (!window.Encloses(s.NoteBar.Area)) Fail($"Die Klaviatur ragt aus dem Bild: {s.NoteBar.Area} in {window}");
        s.NoteBar.Close();
        s.Client.SendContent(new StopPlayMsg());
        await Seconds(0.5);
    }

    /// <summary>Je Instrument ein Ausschnitt, gemischt wie im Spiel, als WAV neben die Bilder; dazu Platte und Glocke, wie sie klingen.</summary>
    private async Task MusicSamples(GameSession s)
    {
        string folder = Path.Combine(ProjectSettings.GlobalizePath(_dir), "hoerproben");
        Directory.CreateDirectory(folder);
        int rate = (int)AudioServer.GetMixRate();
        (string Name, string Piece, (Instrument Kind, Role Role)[] Band)[] takes =
        [
            ("okarina", "sakura", [(Instrument.Ocarina, Role.Lead)]),
            ("blockfloete", "greensleeves", [(Instrument.Recorder, Role.Lead)]),
            ("rahmentrommel", "village_dance", [(Instrument.FrameDrum, Role.Beat)]),
            ("basstrommel", "drunken_sailor", [(Instrument.BassDrum, Role.Beat)]),
            ("laute", "greensleeves", [(Instrument.Lute, Role.Solo)]),
            ("harfe", "canon_d", [(Instrument.Harp, Role.Solo)]),
            ("klavier", "fur_elise", [(Instrument.Piano, Role.Solo)]),
            ("zusammen", "minuet_g", [(Instrument.Recorder, Role.Lead), (Instrument.Lute, Role.Accompany), (Instrument.FrameDrum, Role.Beat)]),
        ];
        foreach (var (name, key, band) in takes)
        {
            var piece = Scores.All[MusicPiece(key)];
            double seconds = Math.Min(32, Arranger.Seconds(piece));
            var from = DateTime.UtcNow;
            float[] x = await Task.Run(() =>
            {
                float[]? sum = null;
                foreach (var (kind, role) in band)
                {
                    var voice = Mixer.Render(kind, [.. Arranger.Part(piece, kind, role).Where(n => n.Start < seconds - 2)], seconds, MusicStage.Source, rate);
                    if (sum is null) sum = voice;
                    else for (int i = 0; i < sum.Length; i++) sum[i] += voice[i];
                }
                float top = Math.Max(1, sum!.Max(MathF.Abs) / 0.95f);
                for (int i = 0; i < sum!.Length; i++) sum[i] /= top;
                return sum;
            });
            MusicStage.Wav(x).SaveToWav(Path.Combine(folder, name + ".wav"));
            Note($"Hörprobe {name}: {piece.Title}, {seconds:0} s, {Loudness.Of(x, rate):0.0} LUFS, Spitze {Loudness.ToDb(x.Max(MathF.Abs)):0.0} dB, gemischt in {(DateTime.UtcNow - from).TotalSeconds:0.0} s");
        }
    }
}
