using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game;

/// <summary>
/// Schritt „Together“: die Welt fürs Heimnetz und fürs Internet öffnen (mit Rückfrage), die Fehlerfälle der Portfreigabe und das Beitreten mit
/// falschem, fehlendem und richtigem Passwort. Der Router ist eine Attrappe, alle Verbindungen gehen über 127.0.0.1. Fotos 6500–6599 (Paket 15).
/// </summary>
public partial class Probe
{
    private const string TogetherWord = "Apfelstrudel 7";

    /// <summary>Attrappe für den Router: legt nichts an, merkt sich nur, was angelegt wäre.</summary>
    public sealed class PretendRouter : IRouter
    {
        /// <summary>„ok“, „none“, „refused“ oder „private“.</summary>
        public static volatile string Answer = "ok";

        public static readonly HashSet<int> Mapped = new();
        public static readonly List<string> Calls = new();

        private static void Called(string what) { lock (Calls) Calls.Add(what); }
        public static int Count { get { lock (Calls) return Mapped.Count; } }

        public bool Find()
        {
            Called("find");
            System.Threading.Thread.Sleep(1500);
            return Answer != "none";
        }

        public string? Add(int port)
        {
            Called("add");
            if (Answer == "refused") return "NotAuthorized";
            lock (Calls) Mapped.Add(port);
            return null;
        }

        public string ExternalAddress() => Answer == "private" ? "100.72.14.9" : "203.0.113.7";

        public string? Remove(int port)
        {
            Called("remove");
            lock (Calls) Mapped.Remove(port);
            return null;
        }
    }

    private async Task<GameSession> OwnWorld()
    {
        _main.StartLocal("together", "Gemeinsam", 20261438, "Anna");
        var s = _main.Session ?? throw new Exception("Welt wurde nicht gestartet");
        await Until(() => s.Loaded, 60, "Welt geladen");
        await Seconds(1.5);
        s.SetPaused(true);
        await Seconds(0.3);
        return s;
    }

    private static T Visible<T>(Node top, Func<T, bool> which, string what) where T : Control =>
        Below<T>(top).FirstOrDefault(c => c.IsVisibleInTree() && which(c)) ?? throw new Exception($"nicht zu sehen: {what}");

    private Task PressButton(Node top, string text) => Click(Visible<Button>(top, b => b.Text == text, "Knopf " + text));

    private void TogetherShot(int number, string name)
    {
        MapMouse(new Vector2(3, 3));
        Shot($"{ContentPacks.ProbesFrom + (int)ContentId.Protection * ContentPacks.ProbesPerPack + number}_{name}");
    }

    private void Expect(bool right, string what)
    {
        if (!right) Fail("Zusammen spielen: " + what);
    }

    private async Task Together()
    {
        // Sicherung: Ohne Attrappe wird kein Knopf gedrückt
        if (Main.Router() is not PretendRouter || !Main.NetworkAddress.Equals(IPAddress.Loopback)) throw new Exception("Keine Router-Attrappe: Abbruch");

        var s = await OwnWorld();
        var pause = s.Pause;
        var server = s.Server!;
        TogetherShot(0, "pause");

        // ---------------- Heimnetz, mit Rückfrage ----------------
        await PressButton(pause, "Fürs Heimnetz öffnen");
        await Seconds(0.3);
        TogetherShot(1, "heimnetz_frage");
        InView(pause.OpenPage, "Rückfrage Heimnetz");
        Expect(server.NetworkPort == 0, "die Rückfrage allein öffnet nichts");
        await PressButton(pause, "Abbrechen");
        await Seconds(0.3);
        Expect(server.NetworkPort == 0, "Abbrechen öffnet nichts");
        await PressButton(pause, "Fürs Heimnetz öffnen");
        await PressButton(pause, "Öffnen");
        await Seconds(0.3);
        Expect(server.NetworkPort != 0 && !server.HasPassword, "fürs Heimnetz offen, ohne Passwort");
        Expect(PretendRouter.Calls.Count == 0, "das Heimnetz fragt keinen Router");
        TogetherShot(2, "heimnetz_offen");

        // ---------------- Internet: kein Router, abgelehnt, private Adresse ----------------
        PretendRouter.Answer = "none";
        await PressButton(pause, "Fürs Internet öffnen");
        await Seconds(0.3);
        TogetherShot(3, "internet_frage_ohne_passwort");
        InView(pause.OpenPage, "Rückfrage Internet");
        pause.PasswordField.Text = TogetherWord;
        pause.PasswordField.EmitSignal(LineEdit.SignalName.TextChanged, TogetherWord);
        await Seconds(0.3);
        TogetherShot(4, "internet_frage_mit_passwort");
        Expect(PretendRouter.Calls.Count == 0, "die Rückfrage allein fragt keinen Router");
        await PressButton(pause, "Öffnen");
        await Seconds(0.2);
        Expect(server.HasPassword, "das Passwort gilt ab jetzt");
        TogetherShot(5, "internet_sucht");
        await Until(() => s.Share?.Status.State == ShareState.NoRouter, 8, "kein Router gemeldet");
        await Seconds(0.3);
        TogetherShot(6, "kein_router");
        Expect(PretendRouter.Count == 0, "ohne Router keine Freigabe");

        foreach (var (answer, state, number, name) in new[] { ("refused", ShareState.Refused, 7, "abgelehnt"), ("private", ShareState.PrivateAddress, 8, "private_adresse") })
        {
            PretendRouter.Answer = answer;
            await PressButton(pause, "Fürs Internet öffnen");
            await PressButton(pause, "Öffnen");
            await Until(() => s.Share?.Status.State == state, 8, name);
            await Seconds(0.3);
            Expect(server.HasPassword, "ein leeres Feld lässt das Passwort");
            TogetherShot(number, name);
            Note($"Im Menü: {pause.InfoText.Replace('\n', ' ')}");
        }
        // Die längste Meldung im kleinsten Fenster, für das die Oberfläche gebaut ist
        var window = GetWindow();
        var size = window.Size;
        window.Size = new Vector2I(1280, 720);
        await Seconds(0.5);
        InView(pause.FindChildren("*", nameof(PanelContainer), true, false).OfType<PanelContainer>().First(p => p.IsVisibleInTree()), "Pausenmenü mit langer Meldung in 1280 × 720");
        TogetherShot(15, "private_adresse_klein");
        window.Size = size;
        await Seconds(0.5);
        Expect(PretendRouter.Count == 1, "bei privater Adresse steht die Freigabe");
        await PressButton(pause, "Speichern und zum Hauptmenü");
        await Seconds(0.5);
        Expect(PretendRouter.Count == 0, "beim Schließen der Welt ist die Freigabe weg");

        // ---------------- Internet: gelingt ----------------
        PretendRouter.Answer = "ok";
        s = await OwnWorld();
        pause = s.Pause;
        server = s.Server!;
        await PressButton(pause, "Fürs Internet öffnen");
        pause.PasswordField.Text = TogetherWord;
        await PressButton(pause, "Öffnen");
        await Until(() => s.Share?.Status.State == ShareState.Open, 8, "offen");
        await Seconds(0.3);
        TogetherShot(9, "internet_offen");
        Note($"Im Menü: {pause.InfoText.Replace('\n', ' ')}");
        Expect(PretendRouter.Count == 1 && PretendRouter.Mapped.Contains(server.NetworkPort), "die Freigabe zeigt auf den Anschluss der Welt");
        using (var guest = GameClient.Connect("127.0.0.1", server.NetworkPort, "Bernd", TimeSpan.FromSeconds(10), default, TogetherWord))
            Expect(guest.IsConnected, "ein Gast kommt mit dem Passwort herein");
        await PressButton(pause, "Speichern und zum Hauptmenü");
        await Seconds(0.5);
        Expect(PretendRouter.Count == 0, "Freigabe wieder weg");
        lock (PretendRouter.Calls) Note($"Router-Attrappe: {string.Join(", ", PretendRouter.Calls)}");

        await JoinWithPassword();
    }

    /// <summary>Aus dem Hauptmenü einer fremden Welt mit Passwort beitreten.</summary>
    private async Task JoinWithPassword()
    {
        using var other = new GameServer(new ServerOptions
        {
            WorldDirectory = Path.Combine(Main.SavesDirectory, "fremd"),
            WorldName = "Fremde Welt",
            Seed = 20261438,
            Port = 0,
            BindAddress = IPAddress.Loopback,
            ViewDistance = 4,
            Password = TogetherWord,
        });
        other.Start();

        var menu = _main.Menu ?? throw new Exception("kein Hauptmenü");
        await Until(() => menu.Scene.IsShown, 20, "die Kulisse steht");
        await Seconds(0.8);
        menu.ShowJoin();
        await Seconds(0.3);
        Visible<LineEdit>(menu, e => !e.Secret && e.PlaceholderText.StartsWith("Adresse", StringComparison.Ordinal), "Adressfeld").Text = $"127.0.0.1:{other.Port}";
        await PressButton(menu, "Beitreten");
        await Until(() => Below<LineEdit>(menu).Any(e => e.Secret && e.IsVisibleInTree()), 10, "Passwortfrage");
        await Seconds(0.3);
        var field = Visible<LineEdit>(menu, e => e.Secret, "Passwortfeld");
        TogetherShot(10, "passwort_fragen");
        await PressButton(menu, "Beitreten");
        await Seconds(0.3);
        TogetherShot(11, "passwort_fehlt");
        Expect(Below<Label>(menu).Any(l => l.IsVisibleInTree() && l.Text == "Bitte das Passwort eingeben."), "leeres Feld wird angesprochen");
        field.Text = "falsch";
        await PressButton(menu, "Beitreten");
        await Until(() => Below<Label>(menu).Any(l => l.IsVisibleInTree() && l.Text.Contains("Falsches Passwort")), 10, "falsches Passwort wird gesagt");
        await Seconds(0.3);
        TogetherShot(12, "passwort_falsch");
        Expect(_main.Session is null && Below<Label>(menu).Any(l => l.IsVisibleInTree() && l.Text.Contains("Falsches Passwort")), "falsches Passwort wird abgelehnt und gesagt");
        Visible<LineEdit>(menu, e => e.Secret, "Passwortfeld").Text = TogetherWord;
        await PressButton(menu, "Beitreten");
        await Until(() => _main.Session is not null, 10, "Beitritt mit dem richtigen Passwort");
        var s = _main.Session!;
        await Until(() => s.Loaded, 60, "fremde Welt geladen");
        await Seconds(1.5);
        TogetherShot(13, "beigetreten");
        s.SetPaused(true);
        await Seconds(0.3);
        TogetherShot(14, "gast_pause");
        Expect(!Below<Button>(s.Pause).Any(b => b.IsVisibleInTree() && b.Text == "Fürs Internet öffnen"), "ein Gast kann nichts öffnen");
        await PressButton(s.Pause, "Speichern und zum Hauptmenü");
        await Seconds(0.5);
        other.Stop();
    }
}
