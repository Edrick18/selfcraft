using System.Net;
using System.Text.Json;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Language;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

public static class LanguageServerTests
{
    /// <summary>
    /// Anna spielt deutsch, Ben englisch, und Ben hat die Welt aufgemacht: Der Server läuft in seinem Programm, das auf Englisch steht. Trotzdem geht jeder Text des Spiels deutsch
    /// über das Netz und in den Spielstand, jeder liest ihn in seiner Sprache, und was ein Spieler schreibt, kommt Wort für Wort an.
    /// </summary>
    [Test]
    public static void TwoLanguagesOnOneServer()
    {
        string dir = MechanicsTests.TempDir();
        ushort pickaxe = Metals.Tool(Metal.Copper, MetalTool.Pickaxe);
        const string annas = "Holz und Stein, Truhe", bens = "Wood and stone, chest", board = "Bens old Forge\nund Truhe";
        BlockPos sign;
        Lang.Use(GameLanguage.English);
        try
        {
            using (var server = new GameServer(new ServerOptions { WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback, ViewDistance = 2, Admins = ["Anna", "Ben"], SpawnCreatures = false }))
            {
                server.Start();
                using var anna = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                using var ben = GameClient.Connect("127.0.0.1", server.Port, "Ben", TimeSpan.FromSeconds(10));
                List<ClientEvent.Chat> toAnna = [], toBen = [];
                void Pump()
                {
                    anna.Poll(e => { if (e is ClientEvent.Chat c) toAnna.Add(c); });
                    ben.Poll(e => { if (e is ClientEvent.Chat c) toBen.Add(c); });
                }
                Assert.Eventually(() => toAnna.Any(c => c.Text.StartsWith("Ben ")), Pump, "Ben ist da");
                Assert.Equal("Ben ist beigetreten.", toAnna.Last(c => c.Text.StartsWith("Ben ")).Text, "auch aus einem englischen Programm kommt es deutsch");

                // Befehle: jeder in seiner Sprache, beide wirken gleich; die Antwort ist unterwegs deutsch
                var o = MechanicsTests.Area(anna, Pump);
                anna.SendChat("/gib Kupferspitzhacke 1");
                ben.SendChat("/give copper_pickaxe 1");
                Assert.Eventually(() => anna.Inventory.CountOf(pickaxe) == 1 && ben.Inventory.CountOf(pickaxe) == 1, Pump, "beide haben die Spitzhacke");
                Assert.Eventually(() => toAnna.Any(c => c.Text.StartsWith("Anna bekommt")) && toBen.Any(c => c.Text.StartsWith("Ben bekommt")), Pump, "die Antworten");
                Assert.Equal("Anna bekommt 1 × Kupferspitzhacke.", toAnna.Last(c => c.Text.StartsWith("Anna bekommt")).Text, "Anna liest");
                Assert.Equal("Ben gets 1 × Copper pickaxe.", Lang.Say(toBen.Last(c => c.Text.StartsWith("Ben bekommt")).Text), "Ben liest");
                ben.SendChat("/time noon");
                Assert.Eventually(() => toBen.Any(c => c.Text.StartsWith("Es ist jetzt 12")), Pump, "die Uhrzeit");
                Assert.Equal("It is now 12:00.", Lang.Say(toBen.Last(c => c.Text.StartsWith("Es ist jetzt 12")).Text), "Ben liest die Uhrzeit");

                ben.SendChat("/spawn polar-bear family");
                Assert.Eventually(() => toBen.Any(c => c.Text.EndsWith("mit zwei Jungen.")), Pump, "die Eisbären");
                Assert.Equal("Female polar bear with two cubs.", Lang.Say(toBen.Last(c => c.Text.EndsWith("mit zwei Jungen.")).Text), "Ben liest, was da steht");

                // Gegenstände: über das Netz geht die Nummer, den Namen liest jeder in seiner Sprache
                string name = ItemRegistry.Get(pickaxe).Name;
                Assert.Equal("Kupferspitzhacke", name, "bei Anna");
                Assert.Equal("Copper pickaxe", Lang.Say(name), "bei Ben");

                // Was Spieler schreiben, kommt bei beiden an, wie es geschrieben wurde
                anna.SendChat(annas);
                ben.SendChat(bens);
                Assert.Eventually(() => new[] { toAnna, toBen }.All(all => all.Any(c => c.Text.EndsWith(annas)) && all.Any(c => c.Text.EndsWith(bens))), Pump, "beide lesen beide");
                Assert.True(toAnna.Concat(toBen).Where(c => c.Text.EndsWith(annas) || c.Text.EndsWith(bens)).All(c => c.Kind == ChatKind.Player), "als Text eines Spielers, den die Anzeige nicht übersetzt");
                sign = o.Offset(2, 0, 0);
                server.SetBlocks((sign.Offset(1, 0, 0), BlockIds.Stone), (sign, (ushort)(Shelves.Sign + 1)), (o.Offset(-1, 0, 0), BlockIds.Chest));
                Assert.Eventually(() => ben.World.GetBlock(sign) == Shelves.Sign + 1 && ben.World.GetBlock(o.Offset(-1, 0, 0)) == BlockIds.Chest, Pump, "Schild und Truhe");
                var stand = new Vec3d(o.X + 0.5, o.Y, o.Z + 0.5);
                ben.SendMove(stand, 0, 0);
                ben.EditSign(sign, board);
                Assert.Eventually(() => anna.SignTexts.GetValueOrDefault(sign) == board && ben.SignTexts.GetValueOrDefault(sign) == board, Pump, "auf dem Schild");

                // Ein Marker, den das Spiel benennt: gespeichert deutsch, gezeigt in der Sprache dessen, der ihn sieht; ein getippter Name bleibt
                ben.QuickMark(stand + new Vec3d(0, 1.6, 0), new Vec3d(-1, -1.1, 0));
                ben.AddMark(o.X, o.Y, o.Z, "Bens Lager", 0x3C7FD9, MarkIcon.Home, false);
                Assert.Eventually(() => ben.Marks.Count == 2, Pump, "zwei Marker");
                Assert.True(ben.Marks.Any(m => m.Name == "Truhe" && m.Shown == "Chest") && ben.Marks.Any(m => m.Shown == "Bens Lager"), $"Marker: {string.Join(", ", ben.Marks.Select(m => $"{m.Name} = {m.Shown}"))}");
            }

            // Im Spielstand steht nichts Übersetztes
            var english = ItemRegistry.All.Select(d => d.Name).Concat(BlockRegistry.All.Where(b => b is not null).Select(b => b.Name)).Append("Punkt 1").Where(n => Lang.Say(n) != n).Select(Lang.Say).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var saved = Directory.EnumerateFiles(dir, "*.json", SearchOption.AllDirectories).SelectMany(f => Texts(JsonDocument.Parse(File.ReadAllBytes(f)).RootElement)).ToHashSet();
            Assert.True(saved.Contains("Truhe") && saved.Contains("Bens Lager") && saved.Contains(board), $"gelesen: {saved.Count} Texte, auch Marker und Schild");
            Assert.True(!saved.Overlaps(english), $"englisch im Spielstand: {string.Join(", ", saved.Intersect(english).Select(t => $"{t} in {string.Join(", ", Directory.EnumerateFiles(dir, "*.json", SearchOption.AllDirectories).Where(f => File.ReadAllText(f).Contains(t)).Select(Path.GetFileName))}"))}");

            // Und wer die Welt danach auf Deutsch öffnet, findet alles, wie es war
            Lang.Use(GameLanguage.German);
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var ben = GameClient.Connect("127.0.0.1", server.Port, "Ben", TimeSpan.FromSeconds(10));
                Assert.Eventually(() => ben.SignTexts.GetValueOrDefault(sign) == board && ben.Marks.Count == 2 && ben.Inventory.CountOf(pickaxe) == 1, () => ben.Poll(_ => { }), "Schild, Marker und Spitzhacke");
                Assert.True(ben.Marks.Any(m => m.Shown == "Truhe"), "der Marker heißt jetzt deutsch");
            }
        }
        finally
        {
            Lang.Use(GameLanguage.German);
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }

    private static IEnumerable<string> Texts(JsonElement e) => e.ValueKind switch
    {
        JsonValueKind.String => [e.GetString()!],
        JsonValueKind.Array => e.EnumerateArray().SelectMany(Texts),
        JsonValueKind.Object => e.EnumerateObject().SelectMany(p => Texts(p.Value)),
        _ => [],
    };
}
