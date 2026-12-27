using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Language;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Die Info-Tafel: was darauf steht, und dass Raum und Temperaturen vom Server die sind, mit denen er rechnet.</summary>
public static class InfoBoardTests
{
    /// <summary>Der 3. Mai im ersten Jahr, mittags.</summary>
    private static GameCalendar May() => new(48, 9) { TotalDays = 4 * 9 + 2.5 };

    private static PlayerStatsMsg Stats(float temperature, float outside, float inside, RoomKind place, float? felt = null, float body = 37, float drunk = 0, float refreshed = 0) =>
        new(15, 15, 900, [1, 2, 3, 4, 5], 40, 40, temperature, body, felt ?? temperature, drunk, 0, refreshed, 0, outside, inside, place);

    private static string[] Lines(PlayerStatsMsg? st, WeatherState? weather = null, int wind = 1) =>
        [.. InfoBoard.Rows(May(), st, new WorldSettings(), weather ?? WeatherState.Clear, wind).Select(r => string.Join(" / ", r.Select(i => i.Text)))];

    [Test]
    public static void OutdoorsOneTemperature()
    {
        var lines = Lines(Stats(12.4f, 12.4f, 12.4f, RoomKind.Outdoors));
        Assert.Equal("3. Mai, Jahr 1|12:00 / Frühling|Draußen|Außen 12 °C|Klar / leichter Wind", string.Join('|', lines), "draußen");
        Assert.Equal("3. Mai, Jahr 1|12:00 / Frühling|Klar / leichter Wind", string.Join('|', Lines(null)), "ehe der Server etwas sagt");
        Assert.True(Lines(Stats(-0.3f, -0.3f, -0.3f, RoomKind.Outdoors, felt: 3)).Contains("Außen 0 °C"), "kein „−0“");
    }

    [Test]
    public static void InARoomBothTemperatures()
    {
        // im ungeheizten Keller rechnet der Körper mit der Luft draußen: „Gefühlt“ stünde dann nur verwirrend daneben
        var cellar = Lines(Stats(24, 24, 7, RoomKind.Cellar));
        Assert.Equal("Keller|Außen 24 °C / Innen 7 °C", string.Join('|', cellar[2..4]), "Keller");
        Assert.True(!cellar.Any(l => l.StartsWith("Gefühlt")), string.Join('|', cellar));
        // in der geheizten Stube ist gefühlt dasselbe wie drinnen
        var warm = Lines(Stats(22, -5, 22, RoomKind.Room));
        Assert.Equal("Raum|Außen −5 °C / Innen 22 °C", string.Join('|', warm[2..4]), "Stube");
        Assert.True(!warm.Any(l => l.StartsWith("Gefühlt")), string.Join('|', warm));
        Assert.True(Lines(Stats(18, 9, 18, RoomKind.Greenhouse)).Contains("Gewächshaus"), "Gewächshaus");
    }

    [Test]
    public static void TheBodyAppearsOnlyWhenItMatters()
    {
        var clothed = Lines(Stats(10, 10, 10, RoomKind.Outdoors, felt: 16));
        Assert.True(clothed.Contains("Gefühlt 16 °C") && !clothed.Any(l => l.StartsWith("Körper")), string.Join('|', clothed));
        var cold = Lines(Stats(-9.6f, -9.6f, -9.6f, RoomKind.Outdoors, felt: -9.6f, body: 36.2f, drunk: 0.4f, refreshed: 30));
        Assert.Equal("Gefühlt −10 °C|Körper 36,2 °C (friert)|beschwipst / erfrischt", string.Join('|', cold[^3..]), "kalt, mit Becher und erfrischt");
        var warming = Lines(Stats(22, -5, 22, RoomKind.Room, body: 35));
        Assert.True(warming.Contains("Körper 35,0 °C (wärmt sich)") && warming.Contains("Gefühlt 22 °C"), string.Join('|', warming));
    }

    [Test]
    public static void WindAndSkyInWords()
    {
        Assert.Equal("windstill leichter Wind mäßiger Wind starker Wind Sturm",
            string.Join(' ', new[] { 0.1, 0.5, 0.9, 1.3, 1.8 }.Select(s => InfoBoard.WindName(InfoBoard.WindLevel(s)))), "Windwörter");
        // Böen um eine Grenze lassen das Wort stehen
        Assert.True(InfoBoard.WindLevel(0.72, 1) == 1 && InfoBoard.WindLevel(0.68, 2) == 2, "knapp darüber und darunter");
        Assert.True(InfoBoard.WindLevel(0.8, 1) == 2 && InfoBoard.WindLevel(0.6, 2) == 1 && InfoBoard.WindLevel(1.8, 0) == 4, "deutlich");

        string Sky(float rain, bool snow, bool thunder, float clouds) => InfoBoard.Sky(new WeatherState(rain, snow, thunder, clouds)).Text;
        Assert.Equal("Klar Bewölkt Regen Schneefall Gewitter",
            string.Join(' ', Sky(0, false, false, 0.2f), Sky(0, false, false, 0.8f), Sky(0.5f, false, false, 1), Sky(0.5f, true, false, 1), Sky(1, false, true, 1)), "Himmel");
    }

    /// <summary>Jeder Text der Tafel hat seine englische Fassung, und jedes Zeichen ist gemalt.</summary>
    [Test]
    public static void EnglishAndPicturesAreComplete()
    {
        var book = Phrasebook.English;
        List<string> texts = [.. Enum.GetValues<RoomKind>().SelectMany(p => InfoBoard.Rows(May(), Stats(-2, -2, 4, p, felt: -8, body: 33, drunk: 0.1f, refreshed: 1), new WorldSettings(), WeatherState.Clear, 0)).SelectMany(r => r.Select(i => i.Text))];
        texts.AddRange(Enumerable.Range(0, 5).Select(InfoBoard.WindName));
        texts.AddRange(["Regen", "Schneefall", "Gewitter", "Bewölkt", "angeheitert", "beschwipst", "betrunken", "kühlt aus", "wärmt sich"]);
        var open = texts.Distinct().Where(t => !char.IsAsciiDigit(t[0]) || t.Contains("Jahr")).Where(t => !book.Knows(t)).ToList();
        Assert.True(open.Count == 0, $"noch deutsch: {string.Join(" | ", open)}");
        Assert.Equal("Inside −4 °C", book.Say("Innen −4 °C"), "Innen");
        Assert.Equal("Body 36,2 °C (getting cold)".Replace(',', '.'), book.Say("Körper 36,2 °C (kühlt aus)"), "Körper");

        foreach (var sign in Enum.GetValues<BoardSign>().Where(s => s != BoardSign.None))
        {
            var sheet = Selfcraft.Core.Painting.BoardSigns.Paint(sign);
            Assert.True(Enumerable.Range(0, sheet.W * sheet.H).Count(i => sheet.Has(i % sheet.W, i / sheet.W)) >= 15, $"{sign}: leer");
        }
    }

    [Test]
    public static void TheServerNamesTheRoomItCalculatesWith()
    {
        using var g = new EstateTests.Game(fireSpeed: 10);
        g.Server.AirTemperatureForTest = 24;
        var o = g.At.Offset(0, 1, 2);
        var feet = o.Offset(2, 0, 2);
        PlayerStatsMsg? Now() => g.Anna.Stats;
        // Zwei Kammern 5 × 3 × 5 nebeneinander, eine aus Stein, eine aus Holz; Glasdach und Freie dazu
        IEnumerable<(BlockPos, ushort)> Room(BlockPos at, ushort wall, ushort roof)
        {
            for (int y = -1; y <= 3; y++)
            for (int z = -1; z <= 5; z++)
            for (int x = -1; x <= 5; x++)
                yield return (at.Offset(x, y, z), y == 3 ? roof : x is < 0 or 5 || z is < 0 or 5 || y < 0 ? wall : BlockIds.Air);
        }

        g.Stand(feet);
        g.Ticks(40);
        Assert.True(Now() is { Place: RoomKind.Outdoors, Outside: 24, Inside: 24 }, $"draußen: {Now()?.Place} {Now()?.Outside} {Now()?.Inside}");

        g.Build([.. Room(o, BlockIds.Granite, BlockIds.Granite)]);
        g.Stand(feet);
        Assert.True(g.Within(60, () => Now() is { Place: RoomKind.Cellar }), $"Stein: {Now()?.Place}");
        // Ein frisch gemauerter Keller ist erst so warm wie draußen und kühlt langsam aus
        g.Server.SetRoomTemperatureForTest(feet, 6);
        Assert.True(g.Within(60, () => Now() is { Outside: 24, Inside: < 10 }), $"der Keller ist kühl: {Now()?.Outside} / {Now()?.Inside}");
        var st = Now()!;
        Assert.True(System.Math.Abs(st.Inside - g.Server.PlaceTemperatureForTest(feet)) < 0.5, $"Keller wie der Fühler: {st.Outside} / {st.Inside}");
        Assert.Equal(st.Inside, st.Temperature, "der Körper spürt die Luft des Kellers");

        g.Build([.. Room(o, BlockIds.Planks, BlockIds.Planks)]);
        Assert.True(g.Within(60, () => Now() is { Place: RoomKind.Room }), $"Holz: {Now()?.Place}");

        g.Server.AirTemperatureForTest = -10;
        g.Build((o, BlockIds.Campfire));
        g.Put(o, ContainerRules.FuelSlot, ItemIds.Charcoal, 64);
        g.Server.LightForTest(o);
        Assert.True(g.Within(20 * 30, () => Now() is { Outside: -10 } s && s.Inside == s.Temperature && s.Inside > -5), $"das Feuer heizt: {Now()?.Inside} / {Now()?.Temperature}");
        st = Now()!;
        Assert.True(st.Place == RoomKind.Room && st.Outside == -10 && st.Inside == st.Temperature, $"geheizt: {st.Outside} / {st.Inside} / {st.Temperature}");

        g.Build((o, BlockIds.Air));
        g.Build([.. Room(o, BlockIds.Planks, Glazing.Block)]);
        Assert.True(g.Within(20 * 20, () => Now() is { Place: RoomKind.Greenhouse }), $"Glasdach: {Now()?.Place}");
        Assert.True(g.Within(20 * 30, () => Now() is { } s && System.Math.Abs(s.Inside - (float)g.Server.ClimateAtForTest(feet).Plant) < 0.5 && s.Inside > s.Outside), $"Gewächshaus: {Now()?.Inside}, {g.Server.ClimateAtForTest(feet)}");

        var msg = Now()!;
        Assert.True(Protocol.Decode(Protocol.Encode(msg).AsSpan(4)) is PlayerStatsMsg back && back.Equals(msg) && back.Place == msg.Place && back.Outside == msg.Outside && back.Inside == msg.Inside, "kommt heil an");
    }
}
