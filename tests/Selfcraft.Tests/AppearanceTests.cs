using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Players;
using Selfcraft.Core.Server;

namespace Selfcraft.Tests;

/// <summary>Aussehen der Spielerfigur: Wahlen, Speichern und dass Mitspieler es sehen.</summary>
public static class AppearanceTests
{
    [Test]
    public static void ChoicesFitIntoTheCodeAndWrapAround()
    {
        Assert.Equal(Enum.GetValues<Feature>().Length, Appearance.FeatureCount, "jedes Merkmal hat seine Liste");
        foreach (var feature in Enum.GetValues<Feature>())
        {
            var choices = Appearance.ChoicesOf(feature);
            Assert.True(choices.Count is >= 2 and <= 16, $"{feature}: {choices.Count} Wahlen passen in vier Bit");
            Assert.Equal(choices.Count, choices.Select(c => c.Name).Distinct().Count(), $"{feature}: Namen verschieden");
            Assert.True(choices.All(c => c.Rgb is null) || choices.All(c => c.Rgb is not null), $"{feature}: entweder Farben oder Formen");
            for (int i = 0; i < choices.Count; i++)
            {
                var look = new Appearance(ulong.MaxValue).With(feature, i);
                Assert.Equal(i, look[feature], $"{feature}: Wahl {i}");
                foreach (var other in Enum.GetValues<Feature>().Where(f => f != feature))
                    Assert.Equal(new Appearance(ulong.MaxValue)[other], look[other], $"{feature} ändert {other} nicht");
            }
            Assert.Equal(choices.Count - 1, default(Appearance).With(feature, -1)[feature], $"{feature}: rückwärts ans Ende");
            Assert.Equal(0, default(Appearance).With(feature, choices.Count)[feature], $"{feature}: vorwärts an den Anfang");
        }
        Assert.Equal(Enum.GetValues<HairStyle>().Length, Appearance.ChoicesOf(Feature.Hair).Count, "Frisuren");
        Assert.Equal(Enum.GetValues<BeardStyle>().Length, Appearance.ChoicesOf(Feature.Beard).Count, "Bärte");
        Assert.Equal(Enum.GetValues<BodyBuild>().Length, Appearance.ChoicesOf(Feature.Build).Count, "Staturen");
    }

    [Test]
    public static void SavingAndRandomLooks()
    {
        var random = new Random(7);
        for (int i = 0; i < 50; i++)
        {
            var look = Appearance.Random(random);
            Assert.Equal(look, Appearance.Parse(look.ToString()), "gespeichert und gelesen");
        }
        Assert.Equal(default, Appearance.Parse(null), "nichts gespeichert: Standardfigur");
        Assert.Equal(default, Appearance.Parse("unsinn"), "Unlesbares: Standardfigur");
        Assert.Equal(0xC9B998, default(Appearance).Rgb(Feature.Underwear), "Standard: leinene Unterwäsche");
        Assert.Equal(Feature.Underwear, Enum.GetValues<Feature>().Last(), "Kleidung ist kein Merkmal mehr, nur die Unterwäsche");
        Assert.Equal(HairStyle.Short, default(Appearance).Hair, "Standard: kurzes Haar");
    }

    [Test]
    public static void OtherPlayersSeeWornGear()
    {
        string dir = MechanicsTests.TempDir();
        using var server = new GameServer(MechanicsTests.Options(dir));
        server.Start();
        ushort helmet = Metals.Armor(Metal.Iron, ArmorPiece.Helmet), coat = ItemIds.FurCoat;
        using var first = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
        ushort[]? seenByBernd = null, seenByAnna = null;
        server.SetArmorForTest("Anna", 0, helmet);
        using var second = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10));
        void Pump()
        {
            first.Poll(e => { if (e is ClientEvent.PlayerWorn w) seenByAnna = w.Worn; });
            second.Poll(e => { if (e is ClientEvent.PlayerWorn w) seenByBernd = w.Worn; });
        }
        Assert.Eventually(() => seenByBernd?[0] == helmet, Pump, "wer später kommt, sieht den Helm");

        server.SetArmorForTest("Bernd", 4, coat);
        Assert.Eventually(() => seenByAnna?[4] == coat, Pump, "Anna sieht Bernd den Mantel anziehen");
        server.SetArmorForTest("Bernd", 4, 0);
        Assert.Eventually(() => seenByAnna?[4] == 0, Pump, "und wieder ausziehen");
        Assert.Equal(ArmorRules.Slots, seenByAnna!.Length, "alle Felder");
    }

    [Test]
    public static void OtherPlayersGetTheLook()
    {
        string dir = MechanicsTests.TempDir();
        using var server = new GameServer(MechanicsTests.Options(dir));
        server.Start();
        var anna = new Appearance(0).With(Feature.Hair, (int)HairStyle.Braid).With(Feature.Underwear, 5);
        var bernd = new Appearance(0).With(Feature.Beard, (int)BeardStyle.Full).With(Feature.Skin, 5);
        var seenByAnna = new List<ClientEvent.PlayerJoined>();
        var seenByBernd = new List<ClientEvent.PlayerJoined>();
        using var first = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10), anna);
        using var second = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10), bernd);
        Assert.Eventually(() => seenByAnna.Count == 1 && seenByBernd.Count == 1, () =>
        {
            first.Poll(e => { if (e is ClientEvent.PlayerJoined j) seenByAnna.Add(j); });
            second.Poll(e => { if (e is ClientEvent.PlayerJoined j) seenByBernd.Add(j); });
        }, "beide sehen einander");
        Assert.Equal(bernd, seenByAnna[0].Look, "Anna sieht Bernds Aussehen (er kam nach ihr)");
        Assert.Equal(anna, seenByBernd[0].Look, "Bernd sieht Annas Aussehen (sie war schon da)");
    }
}
