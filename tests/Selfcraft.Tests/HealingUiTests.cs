using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Heilmittel, Anzeige und Hand: der Klang je Art, die Bewegung der Hand, das Zeichen an der Lebensleiste, der Text am Gegenstand und der Artikel
/// „Heilmittel und Verarzten“ im Lexikon (mit den Heilmitteln der Welt, mit keinem und mit selbstgebauten).
/// </summary>
public static class HealingUiTests
{
    /// <summary>Ein Heilmittel für die Probe, das es in der Welt nicht gibt.</summary>
    private static ItemDef Fake(ushort id, string key, string name, HealInfo heal) => new(id, key, name, 0, Heal: heal);

    private static IEnumerable<ItemDef> Real => ItemRegistry.All.Where(d => d.Heal is not null);

    private static double Loudness(float[] x) => System.Math.Sqrt(x.Sum(v => (double)v * v) / x.Length);

    private static double Brightness(float[] x)
    {
        int crossings = 0;
        for (int i = 1; i < x.Length; i++)
            if (x[i] >= 0 != x[i - 1] >= 0) crossings++;
        return crossings * (double)Synth.Rate / x.Length;
    }

    // ---------------- Klang ----------------

    [Test]
    public static void SoundFollowsTheKindOfHealingItem()
    {
        var plain = new HealInfo(2, 2, 10, 2);
        (string Key, string Name, HealInfo Heal, Sound Expect)[] cases =
        [
            ("linen_bandage", "Leinenverband", plain, Sound.Bandage),
            ("honey_bandage", "Honigverband", plain, Sound.Bandage),
            ("waxed_bandage", "Gewachster Verband", plain, Sound.Bandage),
            ("sterile_bandage", "Steriler Verband", plain, Sound.Bandage),
            ("first_aid_kit", "Verbandskasten", new HealInfo(4, 4, 10, 2, Uses: 5), Sound.Bandage),
            ("poultice", "Kräuterumschlag", plain, Sound.Salve),
            ("wound_salve", "Wundsalbe", new HealInfo(2, 2, 10, 2, Leftover: ItemIds.Bowl), Sound.Salve),
            ("herb_tea", "Heilkräutertee", new HealInfo(1, 4, 10, 2, Warmth: 2, Leftover: ItemIds.Cup), Sound.Drink),
            ("tincture", "Kräutertinktur", new HealInfo(3, 3, 10, 2, Alcohol: 0.2f), Sound.Drink),
            ("healing_draught", "Heiltrank", new HealInfo(5, 5, 10, 2, Alcohol: 0.25f), Sound.Drink),
            ("mystery", "Etwas im Becher", new HealInfo(1, 1, 10, 2, Leftover: ItemIds.Cup), Sound.Drink),
            ("herb_yarrow", "Schafgarbe", new HealInfo(1, 1, 10, 2), Sound.Eat),
            ("herb_lavender", "Lavendel", new HealInfo(1, 1, 10, 2), Sound.Eat),
        ];
        foreach (var (key, name, heal, expect) in cases)
            Assert.Equal(expect, Healing.SoundOf(Fake(2290, key, name, heal)), name);

        // Name und Schlüssel zählen, nicht die Schreibweise
        Assert.Equal(Sound.Bandage, Healing.SoundOf(Fake(2290, "x", "BANDAGE: LEINENVERBAND", plain)), "Groß- und Kleinschreibung");
        Assert.Equal(Sound.Salve, Healing.SoundOf(Fake(2290, "wound_salve", "Etwas", plain)), "der Schlüssel genügt");

        // alles, was es in der Welt gibt: ein Klang, den es auch gibt, und der Leinenverband raschelt
        foreach (var d in Real)
        {
            var sound = Healing.SoundOf(d);
            Assert.True(sound is Sound.Bandage or Sound.Salve or Sound.Drink or Sound.Eat or Sound.Spray, $"{d.Name}: Klang {sound}");
            Assert.True(Sounds.Info(sound).Variants >= 1, $"{d.Name}: der Klang ist beschrieben");
        }
        Assert.Equal(Sound.Bandage, Healing.SoundOf(ItemRegistry.Get(ItemIds.LinenBandage)), "Leinenverband");
    }

    [Test]
    public static void BandageAndSalveSoundsAreShortAudibleAndDifferent()
    {
        foreach (var sound in new[] { Sound.Bandage, Sound.Salve })
        {
            var info = Sounds.Info(sound);
            Assert.True(!info.Loop && info.Variants >= 2 && info.Gain is > 0 and <= 0.6f && info.Range is >= 8 and <= 20, $"{sound}: Angaben (leise, kurze Hörweite, mehrere Spielarten)");
            for (int v = 0; v < info.Variants; v++)
            {
                var x = Synth.Render(sound, v);
                double seconds = x.Length / (double)Synth.Rate;
                Assert.True(seconds is >= 0.4 and <= 1.5, $"{sound}: Länge {seconds:0.00} s");
                Assert.True(x.All(float.IsFinite) && x.Max(System.Math.Abs) <= Synth.Peak + 0.001f, $"{sound}: nicht übersteuert");
                Assert.True(Loudness(x) > 0.03, $"{sound}: zu leise ({Loudness(x):0.000})");
                Assert.True(System.Math.Abs(x[^1]) < 0.01f, $"{sound}: endet ohne Knacken");
            }
            Assert.True(!Synth.Render(sound, 0).SequenceEqual(Synth.Render(sound, 1)), $"{sound}: Spielarten verschieden");
        }
        Assert.True(!Synth.Render(Sound.Bandage, 0).SequenceEqual(Synth.Render(Sound.Salve, 0)), "Verband und Salbe klingen verschieden");
        double Avg(Sound s) => Enumerable.Range(0, Sounds.Info(s).Variants).Average(v => Brightness(Synth.Render(s, v)));
        Assert.True(Avg(Sound.Bandage) > Avg(Sound.Salve) * 1.2, $"Stoff raschelt heller als Salbe schmiert ({Avg(Sound.Bandage):0} gegen {Avg(Sound.Salve):0})");
        Assert.True(Avg(Sound.Bandage) > Avg(Sound.Drink), "und heller als Trinken");
    }

    [Test]
    public static void BandageIsHeardByOthersWhenAnnaAppliesIt()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            using var b = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10));
            var mine = new List<ClientEvent.SoundPlayed>();
            var theirs = new List<ClientEvent.SoundPlayed>();
            void Pump()
            {
                a.Poll(e => { if (e is ClientEvent.SoundPlayed s) mine.Add(s); });
                b.Poll(e => { if (e is ClientEvent.SoundPlayed s) theirs.Add(s); });
            }
            Assert.Eventually(() => a.World.HasChunk(a.StartPosition.ToBlockPos().Chunk) && a.Stats is not null, Pump, "Chunk und Werte");
            server.ClearInventoryForTest("Anna");
            server.SetSlotForTest("Anna", 0, new ItemStack(ItemIds.LinenBandage, 2));
            a.SelectSlot(0);
            Assert.Eventually(() => a.Inventory.SelectedStack.Count == 2, Pump, "Verbände da");
            server.SetHealthForTest("Anna", 4);
            Assert.Eventually(() => a.Stats is { Health: < 4.6f }, Pump, "verletzt");
            a.Eat();
            Assert.Eventually(() => mine.Any(s => s.Sound == Sound.Bandage) && theirs.Any(s => s.Sound == Sound.Bandage), Pump, "Rascheln bei beiden");
            Assert.True(!mine.Any(s => s.Sound == Sound.Eat), "kein Kauen beim Verband");
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    // ---------------- Hand ----------------

    private static readonly HealInfo Plain = new(2, 2, 10, 2);

    /// <summary>Stile, die man bei einem anderen Spieler anders zeigt: Verband, Salbe, Umschlag.</summary>
    private static readonly UseStyle[] OnOtherStyles = [UseStyle.Wrap, UseStyle.Smear, UseStyle.Press];

    [Test]
    public static void HandMotionFollowsTheKindOfHealingItem()
    {
        Assert.Equal(UseStyle.Wrap, UseMotion.StyleOf(Fake(2290, "linen_bandage", "Leinenverband", Plain)), "Verband wird gewickelt");
        Assert.Equal(UseStyle.Wrap, UseMotion.StyleOf(Fake(2290, "first_aid_kit", "Verbandskasten", Plain)), "Kasten wie Verband (Wirkung, Klang, Anlegen bei anderen)");
        Assert.Equal(UseStyle.Kit, UseMotion.HandStyleOf(Fake(2290, "first_aid_kit", "Verbandskasten", Plain)), "aber die Hände halten ihn am Griff und öffnen den Deckel");
        Assert.Equal(UseStyle.Wrap, UseMotion.HandStyleOf(Fake(2290, "first_aid_kit", "Verbandskasten", Plain), offHandFree: false), "ohne freie linke Hand wird er gewickelt wie ein Verband");
        Assert.Equal(UseStyle.Kit, UseMotion.HandStyleOf(Fake(2290, "x", "Verbandskasten", Plain)), "der Name genügt");
        foreach (var d in Real.Where(d => !UseMotion.IsKit(d)))
            Assert.Equal(UseMotion.StyleOf(d), UseMotion.HandStyleOf(d), $"{d.Name}: nur der Verbandskasten hat eine eigene Haltung");
        Assert.Equal(UseStyle.Smear, UseMotion.StyleOf(Fake(2290, "wound_salve", "Wundsalbe", Plain)), "Salbe wird verstrichen");
        Assert.Equal(UseStyle.Press, UseMotion.StyleOf(Fake(2290, "poultice", "Kräuterumschlag", Plain)), "Umschlag wird angedrückt");
        Assert.Equal(UseStyle.Press, UseMotion.StyleOf(Fake(2290, "x", "Warmer Umschlag", Plain)), "der Name genügt");
        Assert.Equal(UseStyle.Sip, UseMotion.StyleOf(Fake(2290, "herb_tea", "Heilkräutertee", Plain)), "Tee wird getrunken");
        Assert.Equal(UseStyle.Sip, UseMotion.StyleOf(Fake(2290, "healing_draught", "Heiltrank", Plain)), "Trank wird getrunken");
        Assert.Equal(UseStyle.Eat, UseMotion.StyleOf(Fake(2290, "herb_yarrow", "Schafgarbe", Plain)), "Kraut wird gekaut");
        foreach (var style in Enum.GetValues<UseStyle>())
        {
            bool arm = style is UseStyle.Wrap or UseStyle.Smear or UseStyle.Press;
            Assert.True(UseMotion.ShowsForearm(style) == arm, $"{style}: den eigenen Unterarm braucht nur, wer wickelt, streicht oder drückt");
            Assert.True(!UseMotion.ShowsForearm(style, onOther: true), $"{style}: bei einem anderen Spieler kein eigener Unterarm im Bild");
        }
        foreach (var d in Real)
        {
            var style = UseMotion.StyleOf(d);
            var sound = UseMotion.StyleOf(Healing.SoundOf(d));
            Assert.True(style == sound || style == UseStyle.Press && sound == UseStyle.Smear, $"{d.Name}: Bewegung und Klang gehören zusammen");
        }
        Assert.Equal(UseStyle.Press, UseMotion.StyleOf(ItemRegistry.Get(ItemIds.Poultice)), "der Kräuterumschlag der Welt");
        Assert.Equal(UseStyle.Wrap, UseMotion.StyleOf(ItemRegistry.Get(ItemIds.LinenBandage)), "der Leinenverband der Welt");
    }

    [Test]
    public static void HandMotionIsSoftAndStaysNear()
    {
        foreach (var style in Enum.GetValues<UseStyle>())
        foreach (bool onOther in new[] { false, true })
        {
            var start = UseMotion.Hand(style, 0, onOther);
            var end = UseMotion.Hand(style, 1, onOther);
            foreach (var (a, b) in new[] { (start.X, end.X), (start.Y, end.Y), (start.Z, end.Z), (start.Pitch, end.Pitch), (start.Yaw, end.Yaw), (start.Roll, end.Roll), (start.Wrist, end.Wrist) })
                Assert.True(System.Math.Abs(a - b) < 1e-4f, $"{style}: Anfang und Ende gleich, damit die Bewegung ohne Sprung von vorn anfängt (auch bei gehaltener Taste)");
            var s0 = UseMotion.Item(style, 0, onOther);
            var s1 = UseMotion.Item(style, 1, onOther);
            Assert.True(System.Math.Abs(s0.Pitch - s1.Pitch) + System.Math.Abs(s0.Yaw - s1.Yaw) + System.Math.Abs(s0.Roll - s1.Roll) + System.Math.Abs(s0.Scale - s1.Scale) < 1e-4f,
                $"{style}: auch der Gegenstand beginnt und endet gleich");
            Assert.Equal(start, UseMotion.Hand(style, -0.5f, onOther), $"{style}: vor dem Anfang bleibt es am Anfang");
            Assert.Equal(end, UseMotion.Hand(style, 1.5f, onOther), $"{style}: nach dem Ende bleibt es am Ende");

            var last = start;
            var lastItem = s0;
            for (int i = 1; i <= 80; i++)
            {
                float p = i / 80f;
                var pose = UseMotion.Hand(style, p, onOther);
                var item = UseMotion.Item(style, p, onOther);
                float[] all = [pose.X, pose.Y, pose.Z, pose.Pitch, pose.Yaw, pose.Roll, pose.Wrist, item.Pitch, item.Yaw, item.Roll, item.Scale];
                Assert.True(all.All(float.IsFinite), $"{style}: nur echte Zahlen");
                // Grenzen der Lage: nach links und vorn, wenig hoch, kleine Drehungen
                float yMax = style == UseStyle.Kit ? 0.45f : 0.2f; // der Deckel des Kastens liegt höher als alles andere: die rechte Hand steigt zu ihm
                Assert.True(pose.X is >= -0.5f and <= 0.1f && pose.Y >= -0.1f && pose.Y <= yMax && pose.Z is >= -0.5f and <= 0.0f, $"{style} p={p:0.00}: die Hand bleibt in Reichweite ({pose.X:0.00}, {pose.Y:0.00}, {pose.Z:0.00})");
                Assert.True(System.Math.Abs(pose.Pitch) <= 0.4f && System.Math.Abs(pose.Yaw) <= 0.9f && System.Math.Abs(pose.Roll) <= 0.2f && System.Math.Abs(pose.Wrist) <= 0.4f, $"{style} p={p:0.00}: die Drehungen bleiben klein");
                Assert.True(System.Math.Abs(item.Pitch) <= 0.9f && System.Math.Abs(item.Yaw) <= 0.5f && System.Math.Abs(item.Roll) <= 0.6f && item.Scale is >= 0.45f and <= 1f, $"{style} p={p:0.00}: der Gegenstand bleibt zur Kamera gedreht und nicht größer als sonst");
                // weich: von einem Bild zum nächsten (1/80 der Anwendung) springt nichts
                Assert.True(System.Math.Abs(pose.X - last.X) < 0.03f && System.Math.Abs(pose.Y - last.Y) < 0.03f && System.Math.Abs(pose.Z - last.Z) < 0.03f
                    && System.Math.Abs(pose.Yaw - last.Yaw) < 0.06f && System.Math.Abs(pose.Wrist - last.Wrist) < 0.06f && System.Math.Abs(item.Roll - lastItem.Roll) < 0.06f
                    && System.Math.Abs(item.Pitch - lastItem.Pitch) < 0.06f, $"{style} p={p:0.00}: Sprung in der Bewegung");
                last = pose;
                lastItem = item;
            }
        }

        // jede Art hat ihren Charakter
        // gemessen an der Mitte des Gegenstands im Bild (Bildpunkte links/oben) und in der Tiefe (Blöcke)
        float Spread(UseStyle style, Func<(float X, float Y, float Depth), float> axis)
        {
            var v = Enumerable.Range(0, 81).Select(i =>
            {
                var c = UseView.PlatePoint(UseMotion.Hand(style, i / 80f), UseMotion.Item(style, i / 80f), 0, 0);
                var s = UseView.Project(c);
                return axis((s.X, s.Y, -c.Z));
            }).ToList();
            return v.Max() - v.Min();
        }
        Assert.True(UseMotion.Hand(UseStyle.Sip, 0.5f).Wrist - UseMotion.Hand(UseStyle.Sip, 0).Wrist > 0.15f, "Trinken kippt zur Mitte hin");
        Assert.True(UseMotion.Item(UseStyle.Sip, 0.5f).Roll - UseMotion.Item(UseStyle.Sip, 0).Roll > 0.3f, "der Becher kippt sacht");
        Assert.True(UseMotion.Item(UseStyle.Sip, 0.5f).Roll < 0.6f, "und nur sacht");
        Assert.True(Spread(UseStyle.Eat, c => c.Y) is > 8 and < 30, "Kauen: der Bissen wippt kaum merklich");
        Assert.True(Spread(UseStyle.Wrap, c => c.Y) > 40 && Spread(UseStyle.Wrap, c => c.Depth) > 0.06f, "Verband: die Hand geht rund um den Arm (hoch, runter, vor, zurück)");
        Assert.True(Spread(UseStyle.Wrap, c => c.X) > 40, "Verband: dabei wandert sie ein Stück am Arm entlang");
        Assert.True(Spread(UseStyle.Smear, c => c.X) > 70 && Spread(UseStyle.Smear, c => c.Y) > 30, "Salbe: streichen und tupfen");
        Assert.True(Spread(UseStyle.Press, c => c.Y) > 50, "Umschlag: er kommt herab und wird angedrückt");
        Assert.True(UseMotion.Item(UseStyle.Press, 0.5f).Pitch < UseMotion.Item(UseStyle.Press, 0).Pitch - 0.3f, "der Umschlag legt sich flach auf den Arm");

        // die Einblendung: Ruhe bei 0, ganz bei 1, dazwischen anteilig
        var key = UseMotion.Hand(UseStyle.Wrap, 0.25f);
        Assert.Equal(default, UseMotion.Scaled(key, 0), "Anteil 0 ist die Ruhelage");
        Assert.Equal(key, UseMotion.Scaled(key, 1), "Anteil 1 ist die ganze Haltung");
        Assert.True(System.Math.Abs(UseMotion.Scaled(key, 0.5f).Yaw - key.Yaw / 2) < 1e-6f, "halb");
        Assert.Equal(key, UseMotion.Mix(key, UseMotion.Hand(UseStyle.Wrap, 0.25f, true), 0), "Mischen: 0 ist die erste Lage");
        Assert.Equal(UseMotion.Hand(UseStyle.Wrap, 0.25f, true), UseMotion.Mix(key, UseMotion.Hand(UseStyle.Wrap, 0.25f, true), 1), "Mischen: 1 ist die zweite Lage");
        float prev = 0;
        for (int i = 0; i <= 20; i++)
        {
            var part = UseMotion.Scaled(key, i / 20f);
            float size = System.Math.Abs(part.X) + System.Math.Abs(part.Y) + System.Math.Abs(part.Z) + System.Math.Abs(part.Yaw);
            Assert.True(size >= prev - 1e-6f, "die Hand kommt stetig herein");
            prev = size;
        }
    }

    // ---------------- Bildlage ----------------

    /// <summary>Wo die Form des Gegenstands (wie sie <c>Models.Item</c> baut) im Bild (1600 × 900) liegt: links, oben, rechts, unten.</summary>
    private static (float X0, float Y0, float X1, float Y1) SolidOnScreen(ItemDef d, UseStyle style, float progress, bool onOther)
    {
        var mesh = Models.Item(d.Id);
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        for (int i = 0; i < mesh.VertexCount; i++)
        {
            var s = UseView.Project(UseMotion.ItemPoint(style, progress, onOther, (mesh.Positions[i * 3], mesh.Positions[i * 3 + 1], mesh.Positions[i * 3 + 2])));
            x0 = System.Math.Min(x0, s.X); x1 = System.Math.Max(x1, s.X);
            y0 = System.Math.Min(y0, s.Y); y1 = System.Math.Max(y1, s.Y);
        }
        return (x0, y0, x1, y1);
    }

    /// <summary>Alle Heilmittel der Welt und je eines, das gekaut würde (Kräuter), mit der Art, wie sie angewendet werden.</summary>
    private static IEnumerable<(ItemDef Def, UseStyle Style)> ShownItems() =>
        Real.Select(d => (d, UseMotion.HandStyleOf(d)))
            .Concat(new[] { ItemIds.HerbYarrow, ItemIds.HerbLavender }.Select(id => (ItemRegistry.Get(id), UseStyle.Eat)));

    [Test]
    public static void ItemStaysClearlyInViewWhileUsed()
    {
        // Die Lage ist an den Bildern des ersten Probelaufs geeicht (Becher, Verband, Salbe: Ränder auf wenige Bildpunkte genau), gemessen wird jetzt an
        // der echten Form (Quader mit Dicke, Dampf, Halme), nicht mehr am Bild. Gefordert: der Gegenstand ganz im Bild, etwa zwischen 40 und 84 % der Höhe
        // (nicht hinter Schnellleiste und Text), nicht breiter als etwa ein Fünftel.
        var seen = new HashSet<UseStyle>();
        foreach (var (d, style) in ShownItems())
        foreach (bool onOther in new[] { false, true })
        {
            seen.Add(style);
            for (int i = 0; i <= 40; i++)
            {
                float p = i / 40f;
                var (x0, y0, x1, y1) = SolidOnScreen(d, style, p, onOther);
                string at = $"{d.Name} ({style}{(onOther ? ", bei anderem" : "")}) bei {p:0.00}: x {x0:0}–{x1:0}, y {y0:0}–{y1:0}";
                Assert.True(x0 >= 200 && x1 <= 1400, $"{at}: seitlich nicht im Blick");
                Assert.True(y0 >= 900 * 0.40f && y1 <= 900 * 0.84f, $"{at}: nicht zwischen 40 und 84 % der Höhe");
                Assert.True(x1 - x0 <= 1600 * 0.22f, $"{at}: breiter als ein Fünftel des Bildes");
                // Gefäße sind kleine Dinge in der Faust: ein Becher höchstens ein Zehntel des Bildes breit, die Schale höchstens 15 %
                if (d.Id is ItemIds.HerbTea or ItemIds.Tincture or ItemIds.HealingDraught) Assert.True(x1 - x0 <= 1600 * 0.10f, $"{at}: der Becher ist breiter als ein Zehntel des Bildes ({x1 - x0:0} Punkte)");
                if (d.Id == ItemIds.WoundSalve) Assert.True(x1 - x0 <= 1600 * 0.15f, $"{at}: die Schale ist breiter als 15 % des Bildes ({x1 - x0:0} Punkte)");
                Assert.True(y1 - y0 <= 900 * 0.40f, $"{at}: höher als zwei Fünftel des Bildes");
            }
        }
        Assert.True(seen.Count == Enum.GetValues<UseStyle>().Length, "jede Art Anwendung wurde geprüft");

        // der rechte Ärmel beginnt an der Schulter außerhalb des Bildes (unten oder zur Seite hinaus), sein Ende darf nie im Bild stehen
        foreach (var style in Enum.GetValues<UseStyle>())
        foreach (bool onOther in new[] { false, true })
        for (int i = 0; i <= 20; i++)
        {
            var pose = UseMotion.Hand(style, i / 20f, onOther);
            var shoulder = (UseView.ShoulderAt.X + pose.X, UseView.ShoulderAt.Y + pose.Y, UseView.ShoulderAt.Z + pose.Z);
            var turn = (UseView.RestPitch + pose.Pitch, UseView.RestYaw + pose.Yaw, pose.Roll);
            foreach (float dx in new[] { -0.06f, 0.06f })
            foreach (float dy in new[] { -0.06f, 0.06f })
            {
                var rear = UseView.Project(UseView.ArmPoint(shoulder, turn, (dx, dy, 0)));
                Assert.True(rear.Y > 900 || rear.X < 0 || rear.X > 1600, $"{style}{(onOther ? " bei anderem" : "")} bei {i / 20f:0.00}: das Ende des rechten Ärmels steht im Bild ({rear.X:0}, {rear.Y:0})");
            }
        }
    }

    [Test]
    public static void HandViewMatchesAHandCalculation()
    {
        // Ruhelage der Faust von Hand gerechnet: Drehung (0,32 | 0,18) der Schulter bei (0,4 | −0,52 | −0,12), Handgelenk 0,46 vor ihr, Faust 0,005 darunter und 0,04 weiter vor
        var rest = UseView.GripAt(default);
        Assert.True(System.Math.Abs(rest.X - 0.3148f) < 0.002f && System.Math.Abs(rest.Y + 0.3674f) < 0.002f && System.Math.Abs(rest.Z + 0.5885f) < 0.002f,
            $"Faust in Ruhe bei ({rest.X:0.0000}, {rest.Y:0.0000}, {rest.Z:0.0000})");

        // Bildlage: Mitte, Brennweite (75 Grad senkrecht) und die Rückrechnung
        var mid = UseView.Project((0, 0, -1));
        Assert.True(System.Math.Abs(mid.X - 800) < 1e-3f && System.Math.Abs(mid.Y - 450) < 1e-3f, "geradeaus liegt in der Bildmitte");
        var up = UseView.Project((0, MathF.Tan(37.5f * MathF.PI / 180), -1));
        Assert.True(System.Math.Abs(up.Y) < 0.05f, "der obere Bildrand liegt bei 37,5 Grad");
        var back = UseView.Project(UseView.Unproject(1234, 567, 0.7f));
        Assert.True(System.Math.Abs(back.X - 1234) < 0.01f && System.Math.Abs(back.Y - 567) < 0.01f, "Unproject und Project passen zusammen");

        // die Rückrechnung der Hand trifft die gewünschte Stelle, bei jeder Armlage
        foreach (var arm in new[] { (0.62f, 0.55f, 0f), (0.3f, 0.12f, 0f), (0.55f, 0.9f, -0.1f) })
        foreach (float wrist in new[] { 0f, 0.3f })
        foreach (var item in new[] { new UseItem(0, 0, 0, 1), new UseItem(-0.5f, -0.3f, 0.4f, 0.8f) })
        {
            var pose = UseView.Solve(UseView.Unproject(700, 520, 0.6f), arm, wrist, item);
            var centre = UseView.Project(UseView.PlatePoint(pose, item, 0, 0));
            Assert.True(System.Math.Abs(centre.X - 700) < 0.1f && System.Math.Abs(centre.Y - 520) < 0.1f, $"Mitte des Gegenstands bei ({centre.X:0.0}, {centre.Y:0.0}) statt (700, 520)");
            Assert.True(System.Math.Abs(pose.Pitch + UseView.RestPitch - arm.Item1) < 1e-5f && System.Math.Abs(pose.Yaw + UseView.RestYaw - arm.Item2) < 1e-5f, "der Arm steht, wie verlangt");
        }
    }

    [Test]
    public static void ReachingOutToAnotherPlayerLooksDifferent()
    {
        foreach (var style in Enum.GetValues<UseStyle>())
        {
            bool differs = false;
            for (int i = 0; i <= 8; i++) differs |= UseMotion.Hand(style, i / 8f) != UseMotion.Hand(style, i / 8f, true);
            Assert.True(differs == (OnOtherStyles.Contains(style) || style == UseStyle.Kit), $"{style}: nur Verband, Salbe, Umschlag und Kasten sehen bei einem anderen Spieler anders aus");
        }
        foreach (var style in OnOtherStyles)
        {
            Assert.True(!UseMotion.ShowsForearm(style, onOther: true) && UseMotion.ShowsForearm(style), $"{style}: bei einem anderen kein Unterarm im Bild");
            for (int i = 0; i <= 8; i++)
            {
                float p = i / 8f;
                var self = UseView.GripAt(UseMotion.Hand(style, p));
                var other = UseView.GripAt(UseMotion.Hand(style, p, true));
                Assert.True(other.Z < self.Z - 0.15f, $"{style} p={p:0.00}: die Hand streckt sich nach vorn ({self.Z:0.00} → {other.Z:0.00})");
                var onScreen = UseView.Project(other);
                Assert.True(onScreen.X is > 640 and < 1120, $"{style} p={p:0.00}: auf den anderen zu, nahe der Bildmitte (x {onScreen.X:0})");
                var item = UseView.Project(UseView.PlatePoint(UseMotion.Hand(style, p, true), UseMotion.Item(style, p, true), 0, 0));
                Assert.True(item.Y is > 900 * 0.5f and < 900 * 0.75f && item.X is > 640 and < 1120, $"{style} p={p:0.00}: Gegenstand auf Brusthöhe unter dem Fadenkreuz ({item.X:0}, {item.Y:0})");
            }
        }
        // und der Unterarm liegt, wo ihn die rechte Hand braucht: unter dem Gegenstand, quer ins Bild, sein Ende außerhalb
        var (shoulder, turn) = UseMotion.Forearm();
        Assert.True(float.IsFinite(shoulder.X + shoulder.Y + shoulder.Z) && turn.Yaw < -0.8f && turn.Pitch > 0.2f, "der linke Unterarm zeigt von links unten nach rechts oben");
        foreach (float dx in new[] { -0.066f, 0.066f })
        foreach (float dy in new[] { -0.066f, 0.066f })
        {
            var rear = UseView.Project(UseView.ArmPoint(shoulder, turn, (dx, dy, UseView.OffSleeveBack)));
            Assert.True(rear.X < 0 || rear.Y > 900, $"das Ende des Ärmels liegt im Bild bei ({rear.X:0}, {rear.Y:0})");
        }
        var wristAt = UseView.Project(UseView.ArmPoint(shoulder, turn, UseView.WristAt));
        Assert.True(wristAt.X is > 700 and < 900 && wristAt.Y is > 550 and < 700, $"das Handgelenk liegt unter der Hand, rechts der Mitte ({wristAt.X:0}, {wristAt.Y:0})");
    }

    // ---------------- Verbandskasten ----------------

    private static (float X, float Y) Screen((float X, float Y, float Z) p)
    {
        var s = UseView.Project(p);
        return (s.X, s.Y);
    }

    /// <summary>Die kleinste konvexe Hülle von Bildpunkten (Andrew), gegen den Uhrzeigersinn bei nach unten wachsendem y.</summary>
    private static List<(float X, float Y)> Hull(IEnumerable<(float X, float Y)> points)
    {
        var p = points.Distinct().OrderBy(a => a.X).ThenBy(a => a.Y).ToList();
        if (p.Count < 3) return p;
        float Cross((float X, float Y) o, (float X, float Y) a, (float X, float Y) b) => (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);
        var hull = new List<(float X, float Y)>();
        foreach (var pt in p) { while (hull.Count >= 2 && Cross(hull[^2], hull[^1], pt) <= 0) hull.RemoveAt(hull.Count - 1); hull.Add(pt); }
        int lower = hull.Count + 1;
        for (int i = p.Count - 2; i >= 0; i--) { while (hull.Count >= lower && Cross(hull[^2], hull[^1], p[i]) <= 0) hull.RemoveAt(hull.Count - 1); hull.Add(p[i]); }
        hull.RemoveAt(hull.Count - 1);
        return hull;
    }

    private static bool Inside(List<(float X, float Y)> hull, (float X, float Y) q)
    {
        if (hull.Count < 3) return false;
        for (int i = 0; i < hull.Count; i++)
        {
            var a = hull[i]; var b = hull[(i + 1) % hull.Count];
            if ((b.X - a.X) * (q.Y - a.Y) - (b.Y - a.Y) * (q.X - a.X) < 0) return false;
        }
        return true;
    }

    /// <summary>
    /// Die Umrisse eines Arms im Bild: der Ärmel (Dicke 0,12, von <paramref name="back"/> hinter der Schulter bis zum Handgelenk) und die Faust (großzügig als Quader),
    /// was vor der Kamera liegt. Großzügig gerechnet: was hier nicht überdeckt wird, ist es sicher nicht.
    /// </summary>
    private static List<(float X, float Y)> ArmOutline((float X, float Y, float Z) shoulder, (float Pitch, float Yaw, float Roll) turn, float back)
    {
        var points = new List<(float X, float Y)>();
        void Add((float X, float Y, float Z) local)
        {
            var p = UseView.ArmPoint(shoulder, turn, local);
            if (p.Z < -0.05f) points.Add(Screen(p));
        }
        for (float z = -0.46f; z <= back + 1e-4f; z += 0.04f)
        foreach (float dx in new[] { -0.06f, 0.06f })
        foreach (float dy in new[] { -0.06f, 0.06f })
            Add((dx, dy, z));
        foreach (float dx in new[] { -0.06f, 0.06f })
        foreach (float dy in new[] { -0.06f, 0.06f })
        foreach (float dz in new[] { -0.57f, -0.43f })
            Add((dx, dy, dz));
        return Hull(points);
    }

    private static (float X, float Y, float Z) RightShoulder(HandPose pose) => (UseView.ShoulderAt.X + pose.X, UseView.ShoulderAt.Y + pose.Y, UseView.ShoulderAt.Z + pose.Z);

    private static (float Pitch, float Yaw, float Roll) RightTurn(HandPose pose) => (UseView.RestPitch + pose.Pitch, UseView.RestYaw + pose.Yaw, pose.Roll);

    [Test]
    public static void TheKitHangsInFrontOfTheChestHeldByTheLeftHandAtItsHandle()
    {
        var kitDef = ItemRegistry.Get(ItemIds.FirstAidKit);
        Assert.Equal(UseStyle.Kit, UseMotion.HandStyleOf(kitDef), "der Verbandskasten hat seine eigene Haltung");
        Assert.True(UseMotion.IsKit(kitDef) && !UseMotion.IsKit(ItemRegistry.Get(ItemIds.LinenBandage)), "nur der Kasten ist der Kasten");

        var form = Models.HealingForm(ItemIds.FirstAidKit)!;
        int front = HealingParts.Tile(HealingParts.KitFront);
        var body = form.First(b => b.Tile == front && b.Y0 < 3);
        // die roten Bildpunkte des Kreuzes, als Punkte der Form (Blöcke um die Mitte): sie liegen auf der Vorderseite des Körpers
        var rgba = TextureAtlas.BuildTileRgba(front);
        var cross = new List<(float X, float Y, float Z)>();
        for (int y = 0; y < 32; y++)
        for (int x = 0; x < 32; x++)
        {
            int i = (y * 32 + x) * 4;
            if (rgba[i] > 130 && rgba[i + 1] < 90 && rgba[i + 2] < 90) cross.Add((((x + 0.5f) / 2) / 16 - 0.5f, (16 - (y + 0.5f) / 2) / 16 - 0.5f, body.Z1 / 16 - 0.5f));
        }
        Assert.True(cross.Count >= 40, $"das Kreuz ist zu finden ({cross.Count} Bildpunkte)");

        float worstCovered = 0;
        foreach (bool onOther in new[] { false, true })
        for (int i = 0; i <= 40; i++)
        {
            float p = i / 40f;
            string at = $"{(onOther ? "bei anderem" : "selbst")} bei {p:0.00}";
            var centre = Screen(UseMotion.ItemCenter(UseStyle.Kit, p, onOther));
            if (!onOther)
                Assert.True(centre.X is > 560 and < 790 && centre.Y is > 470 and < 640, $"{at}: der Kasten hängt vor der Brust, ein wenig links vom Fadenkreuz ({centre.X:0}, {centre.Y:0})");
            else
                Assert.True(centre.X < 560 && centre.Y is > 500 and < 700, $"{at}: bei einem anderen Spieler wird er zur Seite gehalten ({centre.X:0}, {centre.Y:0})");

            // die Vorderseite (+Z, mit dem Kreuz) blickt zur Kamera, der Deckel nach oben
            var o = UseMotion.ItemPoint(UseStyle.Kit, p, onOther, (0, 0, 0));
            var front3 = UseMotion.ItemPoint(UseStyle.Kit, p, onOther, (0, 0, 1));
            var up = UseMotion.ItemPoint(UseStyle.Kit, p, onOther, (0, 1, 0));
            float nz = front3.Z - o.Z, ny = up.Y - o.Y, len = MathF.Sqrt((front3.X - o.X) * (front3.X - o.X) + (front3.Y - o.Y) * (front3.Y - o.Y) + nz * nz);
            Assert.True(nz / len > 0.8f && ny / (UseView.PlateSize * UseMotion.Item(UseStyle.Kit, p, onOther).Scale) > 0.8f, $"{at}: die Vorderseite blickt zur Kamera, oben bleibt oben");

            // die linke Faust umfasst den Griff
            var (leftShoulder, leftTurn) = UseMotion.KitArm(p, onOther);
            var fist = UseView.ArmPoint(leftShoulder, leftTurn, (UseView.WristAt.X + UseView.Grip.X, UseView.WristAt.Y + UseView.Grip.Y, UseView.WristAt.Z + UseView.Grip.Z));
            var handle = UseMotion.ItemPoint(UseStyle.Kit, p, onOther, UseMotion.KitHandle);
            float miss = MathF.Sqrt((fist.X - handle.X) * (fist.X - handle.X) + (fist.Y - handle.Y) * (fist.Y - handle.Y) + (fist.Z - handle.Z) * (fist.Z - handle.Z));
            Assert.True(miss < 0.005f, $"{at}: die linke Faust sitzt am Griff (Abstand {miss:0.0000})");
            Assert.True(Screen(handle).Y < centre.Y - 40, $"{at}: der Griff sitzt oben am Kasten");
            // der linke Ärmel kommt von links herein, sein Ende bleibt außerhalb des Bildes oder hinter der Kamera
            foreach (float dx in new[] { -0.066f, 0.066f })
            foreach (float dy in new[] { -0.066f, 0.066f })
            {
                var rearAt = UseView.ArmPoint(leftShoulder, leftTurn, (dx, dy, UseView.OffSleeveBack));
                var rear = UseView.Project(rearAt);
                Assert.True(rearAt.Z > -0.05f || rear.X < 0 || rear.Y > 900, $"{at}: das Ende des linken Ärmels steht im Bild ({rear.X:0}, {rear.Y:0})");
            }

            // das Kreuz bleibt zu sehen: weder Hände noch Arme noch Ärmel liegen darüber (großzügig gerechnet, ohne die Tiefe zu beachten)
            var rightPose = UseMotion.Hand(UseStyle.Kit, p, onOther);
            var hulls = new[] { ArmOutline(leftShoulder, leftTurn, UseView.OffSleeveBack), ArmOutline(RightShoulder(rightPose), RightTurn(rightPose), 0) };
            int covered = cross.Count(c => hulls.Any(h => Inside(h, Screen(UseMotion.ItemPoint(UseStyle.Kit, p, onOther, c)))));
            worstCovered = MathF.Max(worstCovered, covered / (float)cross.Count);
            Assert.True(covered <= cross.Count * 0.05f, $"{at}: Hände oder Arme verdecken das rote Kreuz ({covered} von {cross.Count} Bildpunkten)");
        }

        // die rechte Hand greift den Deckel, hebt ihn und lässt ihn wieder: Anfang und Ende gleich
        var start = UseView.GripAt(UseMotion.Hand(UseStyle.Kit, 0));
        var lid = UseMotion.ItemPoint(UseStyle.Kit, 0, false, UseMotion.KitLid);
        Assert.True(MathF.Abs(start.X - lid.X) + MathF.Abs(start.Y - lid.Y) + MathF.Abs(start.Z - lid.Z) < 0.01f, "die rechte Faust liegt am Deckel");
        var opened = UseView.GripAt(UseMotion.Hand(UseStyle.Kit, 0.5f));
        Assert.True(opened.Y > start.Y + 0.03f && opened.Z < start.Z - 0.01f, $"der Deckel wird gehoben (Faust {start.Y:0.000} → {opened.Y:0.000})");
        var right = Screen(UseView.GripAt(UseMotion.Hand(UseStyle.Kit, 0.5f)));
        Assert.True(right.X > Screen(UseMotion.ItemCenter(UseStyle.Kit, 0.5f)).X, "die rechte Hand ist rechts vom Kreuz, die linke links davon");
        Assert.True(worstCovered <= 0.05f, "das Kreuz ist stets frei");
    }

    // ---------------- Gefäße: Öffnung und Spiegel sind zu sehen ----------------

    /// <summary>
    /// Malt die Form eines Gegenstands so, wie die Hand sie zeigt (1600 × 900, Tiefenpuffer), und zählt die Bildpunkte, die man vom Spiegel
    /// (<paramref name="tile"/>) sieht, und alle des Gegenstands.
    /// </summary>
    private static (int Fill, int All) Painted(ushort id, int tile, UseStyle style, float progress, bool onOther)
    {
        const int w = 1600, h = 900;
        var mesh = Models.Item(id);
        int n = mesh.VertexCount;
        var sx = new float[n]; var sy = new float[n]; var inv = new float[n];
        for (int i = 0; i < n; i++)
        {
            var c = UseMotion.ItemPoint(style, progress, onOther, (mesh.Positions[i * 3], mesh.Positions[i * 3 + 1], mesh.Positions[i * 3 + 2]));
            var s = UseView.Project(c);
            sx[i] = s.X; sy[i] = s.Y; inv[i] = 1f / System.Math.Max(0.01f, -c.Z);
        }
        var near = new float[w * h];
        var layer = new int[w * h];
        Array.Fill(layer, -1);
        for (int t = 0; t + 2 < mesh.Indices.Count; t += 3)
        {
            int a = mesh.Indices[t], b = mesh.Indices[t + 1], c = mesh.Indices[t + 2];
            float den = (sy[b] - sy[c]) * (sx[a] - sx[c]) + (sx[c] - sx[b]) * (sy[a] - sy[c]);
            if (System.Math.Abs(den) < 1e-6f) continue;
            int x0 = System.Math.Max(0, (int)System.Math.Floor(System.Math.Min(sx[a], System.Math.Min(sx[b], sx[c]))));
            int x1 = System.Math.Min(w - 1, (int)System.Math.Ceiling(System.Math.Max(sx[a], System.Math.Max(sx[b], sx[c]))));
            int y0 = System.Math.Max(0, (int)System.Math.Floor(System.Math.Min(sy[a], System.Math.Min(sy[b], sy[c]))));
            int y1 = System.Math.Min(h - 1, (int)System.Math.Ceiling(System.Math.Max(sy[a], System.Math.Max(sy[b], sy[c]))));
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                float l0 = ((sy[b] - sy[c]) * (px - sx[c]) + (sx[c] - sx[b]) * (py - sy[c])) / den;
                float l1 = ((sy[c] - sy[a]) * (px - sx[c]) + (sx[a] - sx[c]) * (py - sy[c])) / den;
                float l2 = 1 - l0 - l1;
                if (l0 < 0 || l1 < 0 || l2 < 0) continue;
                float z = l0 * inv[a] + l1 * inv[b] + l2 * inv[c]; // 1 / Tiefe: je größer, desto näher
                int k = y * w + x;
                if (layer[k] >= 0 && z <= near[k]) continue;
                near[k] = z;
                layer[k] = (int)mesh.Layers[a];
            }
        }
        int fill = 0, all = 0;
        foreach (int l in layer)
        {
            if (l < 0) continue;
            all++;
            if (l == tile) fill++;
        }
        return (fill, all);
    }

    [Test]
    public static void VesselsShowTheirOpeningAndContentsInEveryStageOfTheHand()
    {
        // Becher und Schale blicken schräg von oben in die Öffnung: ihre Oberkante ist zur Kamera gekippt (Neigung nach vorn), beim Trinken noch mehr
        foreach (var style in new[] { UseStyle.Sip, UseStyle.Smear })
        foreach (bool onOther in new[] { false, true })
        for (int i = 0; i <= 20; i++)
            Assert.True(UseMotion.Item(style, i / 20f, onOther).Pitch >= 0.4f, $"{style}{(onOther ? " bei anderem" : "")} bei {i / 20f:0.00}: die Öffnung ist nicht zur Kamera gekippt");
        Assert.True(UseMotion.Item(UseStyle.Sip, 0.5f).Pitch > UseMotion.Item(UseStyle.Sip, 0).Pitch + 0.15f, "beim Trinken kippt der Becher noch weiter");

        var spiegel = new (ushort Id, int Tile, string Name, float MinShare, int MinPoints)[]
        {
            (ItemIds.HerbTea, HealingParts.Tile(HealingParts.TeaSurface), "Tee", 0.10f, 1200),
            (ItemIds.Tincture, HealingParts.Tile(HealingParts.TinctureSurface), "Tinktur", 0.10f, 1200),
            (ItemIds.HealingDraught, HealingParts.Tile(HealingParts.DraughtSurface), "Trank", 0.10f, 1200),
            (ItemIds.WoundSalve, HealingParts.Tile(HealingParts.Salve), "Salbe", 0.30f, 4000),
        };
        foreach (var (id, tile, name, minShare, minPoints) in spiegel)
        {
            var style = UseMotion.HandStyleOf(ItemRegistry.Get(id));
            foreach (bool onOther in new[] { false, true })
            for (int i = 0; i <= 10; i++)
            {
                float p = i / 10f;
                var (fill, all) = Painted(id, tile, style, p, onOther);
                string at = $"{name} ({style}{(onOther ? ", bei anderem" : "")}) bei {p:0.00}";
                Assert.True(all > 3000, $"{at}: der Gegenstand ist kaum im Bild ({all} Punkte)");
                Assert.True(fill >= minPoints && fill >= all * minShare, $"{at}: vom Spiegel sind nur {fill} von {all} Bildpunkten zu sehen (verlangt: {minPoints} und {minShare:P0})");
            }
        }

        // der Inhalt leuchtet: hell und in der Farbe, die man von ihm erwartet
        float Light((byte R, byte G, byte B) c) => 0.30f * c.R + 0.59f * c.G + 0.11f * c.B;
        var tea = TextureAtlas.AverageColor(HealingParts.Tile(HealingParts.TeaSurface));
        var tincture = TextureAtlas.AverageColor(HealingParts.Tile(HealingParts.TinctureSurface));
        var draught = TextureAtlas.AverageColor(HealingParts.Tile(HealingParts.DraughtSurface));
        var salve = TextureAtlas.AverageColor(HealingParts.Tile(HealingParts.Salve));
        Assert.True(tea.G >= tea.R * 0.78f && tea.R >= tea.B * 2.2f && Light(tea) >= 120, $"Tee: grünbraun und hell ({tea.R}, {tea.G}, {tea.B})");
        Assert.True(tincture.R >= 200 && tincture.G is >= 120 and <= 175 && tincture.B <= 70 && Light(tincture) >= 130, $"Tinktur: bernsteinfarben ({tincture.R}, {tincture.G}, {tincture.B})");
        Assert.True(draught.R >= 225 && draught.G is >= 170 and <= 225 && draught.B <= 100 && Light(draught) >= 170, $"Trank: golden ({draught.R}, {draught.G}, {draught.B})");
        Assert.True(salve.R >= 185 && salve.G >= 180 && salve.B <= 130 && salve.G >= salve.B + 60 && Light(salve) >= 170, $"Salbe: hellgelb mit Grün ({salve.R}, {salve.G}, {salve.B})");
        Assert.True(Light(draught) > Light(tincture) && Light(tincture) > Light(tea) - 10, "Trank golden, heller als die Tinktur");
    }

    // ---------------- Zeichen an der Lebensleiste ----------------

    [Test]
    public static void HealingSignShowsOnlyWhileHealingRuns()
    {
        PlayerStatsMsg Stats(float health, float regen) => new(health, 20, 800, new float[5], 10, 10, 15, Regen: regen);
        Assert.True(HealingSign.Shown(Stats(10, 2)), "Heilung steht aus: Zeichen");
        Assert.True(HealingSign.Shown(Stats(10, 0.06f)), "knapp darüber");
        Assert.True(!HealingSign.Shown(Stats(10, 0.05f)) && !HealingSign.Shown(Stats(10, 0)), "nichts steht aus: kein Zeichen");
        Assert.True(!HealingSign.Shown(Stats(20, 0)), "volles Leben mit einem Heilmittel in der Hand: nichts anzuzeigen");
        Assert.True(!HealingSign.Shown(null), "ohne Werte nichts");

        Assert.True(HealingSign.Pulse(0) < 0.001f && System.Math.Abs(HealingSign.Pulse(HealingSign.Period / 2) - 1) < 0.001f && HealingSign.Pulse(HealingSign.Period) < 0.001f, "ein weiches Auf und Ab");
        for (double t = 0; t < 10; t += 0.07)
            Assert.True(HealingSign.Pulse(t) is >= 0 and <= 1.0001f, "immer zwischen 0 und 1");
        Assert.True(HealingSign.Period >= 1.5, "ruhig, nicht flackernd");
    }

    // ---------------- Text am Gegenstand ----------------

    [Test]
    public static void ItemTextSaysWhatTheHealingItemDoes()
    {
        Assert.Equal("heilt 3 sofort, dazu 2 über 10 s", Healing.Describe(new HealInfo(3, 2, 10, 2)), "sofort und über Zeit");
        Assert.Equal("heilt 4 sofort", Healing.Describe(new HealInfo(4, 0, 0, 2)), "nur sofort");
        Assert.Equal("heilt 4 über 12 s", Healing.Describe(new HealInfo(0, 4, 12, 2)), "nur über Zeit");
        string full = Healing.Describe(new HealInfo(1.5f, 3, 20, 2, Alcohol: 0.2f, Warmth: 2));
        Assert.True(full.StartsWith("heilt 1", StringComparison.Ordinal) && full.Contains(" sofort, dazu 3 über 20 s, wärmt um 2 °C, steigt zu Kopf"), $"mit Wärme und Rausch: {full}");
        Assert.Equal("heilt 3 sofort, dazu 3 über 10 s; noch 4 von 5 Anwendungen", Healing.Describe(new HealInfo(3, 3, 10, 2, Uses: 5), 1), "Verbandskasten: übrige Anwendungen");

        // so steht es im Hovertext und im Inventar
        string hover = ItemRegistry.Describe(new ItemStack(ItemIds.LinenBandage, 3));
        Assert.Equal($"Leinenverband (heilt 3 sofort, dazu {3.5f:0.#} über 16 s)", hover, "Hovertext des Leinenverbands");
        foreach (var d in Real)
        {
            string text = ItemRegistry.Describe(new ItemStack(d.Id, 1));
            Assert.True(text.StartsWith(d.Name + " (heilt ", StringComparison.Ordinal) && text.EndsWith(')'), $"{d.Name}: Hovertext sagt, was es heilt: {text}");
            Assert.True(!text.Contains('\n') && text.Length < 160, $"{d.Name}: Hovertext kurz");
        }
    }

    [Test]
    public static void NaturalHealingMatchesWhatTheArticleSays()
    {
        // der Artikel nennt: ein Lebenspunkt je 30 Sekunden, 5 Sättigung je Lebenspunkt; Heilmittel kosten nichts
        var settings = new WorldSettings();
        var hurt = new Vitals(settings) { Health = 5 };
        var whole = new Vitals(settings);
        var damage = new List<(float, DamageCause)>();
        for (int i = 0; i < 30; i++)
        {
            hurt.Tick(1, new VitalsInput(0, false, 15), damage);
            whole.Tick(1, new VitalsInput(0, false, 15), damage);
        }
        Assert.True(System.Math.Abs(hurt.Health - 6) < 0.05f, $"ein Punkt in 30 Sekunden, es waren {hurt.Health - 5:0.00}");
        Assert.True(System.Math.Abs(whole.Satiety - hurt.Satiety - 5) < 0.2f, $"fünf Sättigung je Punkt, es waren {whole.Satiety - hurt.Satiety:0.00}");

        var tended = new Vitals(settings) { Health = 5 };
        var rested = new Vitals(settings) { Health = 5 };
        tended.ApplyHeal(new HealInfo(3, 3, 10, 2));
        for (int i = 0; i < 10; i++)
        {
            tended.Tick(1, new VitalsInput(0, false, 15), damage);
            rested.Tick(1, new VitalsInput(0, false, 15), damage);
        }
        Assert.True(tended.Health - rested.Health > 5.9f, $"das Heilmittel heilt ({tended.Health - rested.Health:0.0} mehr)");
        Assert.True(System.Math.Abs(tended.Satiety - rested.Satiety) < 0.05f, "ein Heilmittel kostet keine Sättigung");
    }

    [Test]
    public static void ItemPageShowsWhatTheItemHeals()
    {
        foreach (var d in Real)
        {
            var page = Lexicon.Find(Lexicon.ItemPageId(d.Id))!;
            var rows = TableOf(page, "Eigenschaft|Wert");
            var h = d.Heal!;
            Assert.True((h.Instant > 0) == rows.Any(r => r.StartsWith("Heilt sofort|", StringComparison.Ordinal)), $"{d.Name}: Zeile „Heilt sofort“");
            Assert.True((h.Over > 0) == rows.Any(r => r.StartsWith("Heilt über Zeit|", StringComparison.Ordinal)), $"{d.Name}: Zeile „Heilt über Zeit“");
            Assert.True(rows.Any(r => r.StartsWith("Dauer der Anwendung|", StringComparison.Ordinal)) && rows.Any(r => r.StartsWith("Epoche|" + RuinChests.EpochName(h.Epoch), StringComparison.Ordinal)), $"{d.Name}: Dauer und Epoche");
            Assert.True((h.Warmth > 0) == rows.Any(r => r.StartsWith("Wärmt um|", StringComparison.Ordinal)), $"{d.Name}: Zeile „Wärmt um“");
            Assert.True((h.Alcohol > 0) == rows.Any(r => r.StartsWith("Rausch|", StringComparison.Ordinal)), $"{d.Name}: Zeile „Rausch“");
            Assert.True((h.Uses > 1) == rows.Any(r => r.StartsWith("Anwendungen|", StringComparison.Ordinal)), $"{d.Name}: Zeile „Anwendungen“");
            Assert.True(!rows.Any(r => r.StartsWith("Haltbarkeit|", StringComparison.Ordinal)), $"{d.Name}: Anwendungen sind keine Haltbarkeit");
        }
        var bandage = TableOf(Lexicon.Find(Lexicon.ItemPageId(ItemIds.LinenBandage))!, "Eigenschaft|Wert");
        Assert.True(bandage.Any(r => r.StartsWith("Heilt sofort|3", StringComparison.Ordinal)) && bandage.Any(r => r.StartsWith($"Heilt über Zeit|{3.5f:0.#}", StringComparison.Ordinal))
            && bandage.Any(r => r.StartsWith("Epoche|Kupferzeit", StringComparison.Ordinal)), "Leinenverband: 3 sofort, 3,5 über Zeit, Kupferzeit");
    }

    // ---------------- Der Artikel „Heilmittel und Verarzten“ ----------------

    private static IReadOnlyList<string> TableOf(LexiconPage page, string headerStart) =>
        page.Parts.First(p => p.Kind == PartKind.Table && p.Lines[0].StartsWith(headerStart, StringComparison.Ordinal)).Lines;

    private static IEnumerable<string> HealTables(LexiconPage page) =>
        page.Parts.Where(p => p.Kind == PartKind.Table && p.Lines[0] == Lexicon.HealHead).SelectMany(p => p.Lines.Skip(1));

    [Test]
    public static void HealGuideExistsIsListedAndFoundBySearch()
    {
        var page = Lexicon.Find("guide:heilen");
        Assert.True(page is not null, "es gibt den Artikel guide:heilen");
        Assert.True(Lexicon.Guides.Any(g => g.Id == "guide:heilen") && Lexicon.Pages.Count(p => p.Id == "guide:heilen") == 1, "im Index, einmal");
        Assert.True(page!.Category == Lexicon.Life && Lexicon.Categories.Contains(page.Category) && page.Title == "Heilmittel und Verarzten", "bei „Leben“");
        foreach (string word in new[] { "Heilmittel", "Verarzten", "verarzten", "heilmittel und verarzten", "Verbände", "Tinktur" })
        {
            var hits = Lexicon.Search(word);
            Assert.True(hits.Any(p => p.Id == "guide:heilen"), $"die Suche nach „{word}“ findet den Artikel");
        }
        Assert.True(Lexicon.Search("Heilmittel").Take(3).Any(p => p.Id == "guide:heilen"), "„Heilmittel“: der Artikel unter den ersten");

        // von den Heilmitteln führt die Hilfe (H) zum Artikel, und ihre Seiten verweisen auf ihn
        foreach (var d in Real)
        {
            Assert.Equal("guide:heilen", Lexicon.HelpFor(d.Id), $"{d.Name}: H führt zum Artikel");
            Assert.True(page.About.Contains(d.Id), $"{d.Name}: im About");
            var item = Lexicon.Find(Lexicon.ItemPageId(d.Id));
            Assert.True(item is not null && item.Parts.Any(p => p.Kind == PartKind.See && p.Lines.Contains("guide:heilen")), $"{d.Name}: die Gegenstandsseite verweist auf den Artikel");
        }
    }

    [Test]
    public static void HealGuideTableHasARowPerHealingItemSortedByEpoch()
    {
        var page = Lexicon.Find("guide:heilen")!;
        var rows = HealTables(page).ToList();
        Assert.Equal(Real.Count(), rows.Count, "eine Zeile je Heilmittel in der Welt");
        foreach (var d in Real)
        {
            var row = rows.FirstOrDefault(l => l.StartsWith(d.Name + "|", StringComparison.Ordinal));
            Assert.True(row is not null, $"{d.Name}: Zeile");
            var cells = row!.Split('|');
            Assert.Equal(6, cells.Length, $"{d.Name}: sechs Spalten");
            var h = d.Heal!;
            Assert.True((h.Instant > 0) == (cells[1] != "–") && (h.Over > 0) == (cells[2] != "–"), $"{d.Name}: sofort und über Zeit");
            Assert.True(cells[3].EndsWith(" s", StringComparison.Ordinal), $"{d.Name}: Dauer der Anwendung");
            bool known = ItemCatalog.RecipesFor(d.Id).Any() || ItemCatalog.ProcessesFor(d.Id).Any() || ItemCatalog.Source(d.Id).Length > 0;
            Assert.True(cells[5].Length > 0 && (cells[5] != "–" || !known), $"{d.Name}: Herstellung oder Fundort steht da, wenn der Katalog es kennt ({cells[5]})");
            Assert.True((h.Warmth > 0) == cells[4].Contains("wärmt") && (h.Alcohol > 0) == cells[4].Contains("Kopf") && (h.Uses > 1) == cells[4].Contains("Anwendungen"), $"{d.Name}: Besonderheit");
        }
        var leinen = rows.First(l => l.StartsWith("Leinenverband|", StringComparison.Ordinal)).Split('|');
        Assert.True(leinen[5].StartsWith("Raster: ", StringComparison.Ordinal) && leinen[5].Contains(ItemRegistry.Get(ItemIds.Linen).Name), $"Leinenverband: wie man ihn herstellt ({leinen[5]})");

        // je Epoche eine Überschrift mit eigener Tabelle, die älteren zuerst
        int last = -1;
        foreach (var epoch in Enum.GetValues<Epoch>())
        {
            if (!Real.Any(d => d.Heal!.Epoch == epoch)) continue;
            int at = page.Parts.ToList().FindIndex(p => p.Kind == PartKind.Heading && p.Lines[0] == RuinChests.EpochName(epoch));
            Assert.True(at > last, $"{RuinChests.EpochName(epoch)}: Überschrift nach der vorigen Epoche");
            last = at;
            Assert.True(page.Parts[at + 1].Kind == PartKind.Table && page.Parts[at + 1].Lines.Count - 1 == Real.Count(d => d.Heal!.Epoch == epoch), $"{RuinChests.EpochName(epoch)}: Tabelle mit allen Heilmitteln dieser Zeit");
            Assert.True(page.Parts[at + 2].Kind == PartKind.Items && page.Parts[at + 2].Ids.Count == page.Parts[at + 1].Lines.Count - 1, $"{RuinChests.EpochName(epoch)}: Bilder dazu");
        }
        Assert.True(last > 0, "mindestens eine Epoche mit Heilmitteln");
    }

    [Test]
    public static void HealGuideWorksWithNoneWithOneAndWithManyHealingItems()
    {
        // keins: nur Text, keine Tabelle, nichts Ungültiges
        var none = Lexicon.HealPage([]);
        Assert.True(!none.Parts.Any(p => p.Kind == PartKind.Table) && none.Parts.Any(p => p.Kind == PartKind.Text && p.Lines[0].Contains("noch keine Heilmittel")), "ohne Heilmittel ein Satz statt der Tabelle");
        Assert.True(none.Parts.Count >= 5 && none.About.Count == 0, "die Regeln stehen trotzdem da");

        // nur der Leinenverband
        var one = Lexicon.HealPage([ItemRegistry.Get(ItemIds.LinenBandage)]);
        var oneRows = HealTables(one).ToList();
        Assert.True(oneRows.Count == 1 && oneRows[0].StartsWith("Leinenverband|", StringComparison.Ordinal), "eine Zeile");
        Assert.True(one.Parts.Count(p => p.Kind == PartKind.Table) == 1, "eine Tabelle");
        Assert.True(!one.Parts.Any(p => p.Kind == PartKind.Heading && p.Lines[0].Contains("Rausch")), "ohne Rausch und Wärme kein Abschnitt dazu");
        Assert.True(one.Parts.Any(p => p.Kind == PartKind.List && p.Lines.Any(l => l.Contains("Leinenverband"))), "der Rat nennt den Verband");

        // zwanzig und mehr, durch alle Epochen, mit allem, was es gibt
        var many = new List<ItemDef>();
        ushort id = 2288;
        foreach (var epoch in Enum.GetValues<Epoch>())
        {
            many.Add(Fake(id++, $"bandage_{epoch}", $"Verband {epoch}", new HealInfo(2 + (int)epoch, 2, 10, 2, Epoch: epoch)));
            many.Add(Fake(id++, $"tea_{epoch}", $"Tee {epoch}", new HealInfo(1, 3 + (int)epoch, 15, 2, Warmth: 2, Leftover: ItemIds.Cup, Epoch: epoch)));
            many.Add(Fake(id++, $"tincture_{epoch}", $"Tinktur {epoch}", new HealInfo(4, 4, 12, 3, Alcohol: 0.25f, Epoch: epoch)));
            many.Add(Fake(id++, $"first_aid_kit_{epoch}", $"Verbandskasten {epoch}", new HealInfo(3, 3, 10, 2, Uses: 4, Epoch: epoch)));
        }
        var big = Lexicon.HealPage(many);
        var bigRows = HealTables(big).ToList();
        Assert.Equal(many.Count, bigRows.Count, "eine Zeile je Heilmittel, auch bei vielen");
        Assert.True(bigRows.All(r => r.Split('|').Length == 6), "immer sechs Spalten");
        foreach (var d in many.Where(d => d.Name.Contains("Tee")))
        {
            string row = bigRows.First(r => r.StartsWith(d.Name + "|", StringComparison.Ordinal));
            Assert.True(row.Contains("wärmt um 2") && row.Contains("lässt Tonbecher zurück"), $"{d.Name}: Wärme und Becher: {row}");
        }
        foreach (var d in many.Where(d => d.Name.Contains("Tinktur")))
            Assert.True(bigRows.First(r => r.StartsWith(d.Name + "|", StringComparison.Ordinal)).Contains("steigt zu Kopf"), $"{d.Name}: Rausch");
        foreach (var d in many.Where(d => d.Name.Contains("Verbandskasten")))
            Assert.True(bigRows.First(r => r.StartsWith(d.Name + "|", StringComparison.Ordinal)).Contains("4 Anwendungen"), $"{d.Name}: Anwendungen");
        Assert.True(big.Parts.Any(p => p.Kind == PartKind.Heading && p.Lines[0].Contains("Rausch")), "mit Rausch, Wärme und Anwendungen gibt es den Abschnitt");
        Assert.Equal(Enum.GetValues<Epoch>().Length, big.Parts.Count(p => p.Kind == PartKind.Table), "eine Tabelle je Epoche");
        foreach (var part in big.Parts)
        {
            bool full = part.Kind switch
            {
                PartKind.Items => part.Ids.Count > 0,
                _ => part.Lines.Count > 0 && part.Lines.All(l => l.Trim().Length > 0),
            };
            Assert.True(full, $"leerer Baustein {part.Kind}");
        }
    }

    [Test]
    public static void HealGuideLinksAreAliveAndOtherGuidesLinkHere()
    {
        // jeder Verweis und jedes Bild des Artikels (mit keinem, einem und allen Heilmitteln) gibt es
        foreach (var page in new[] { Lexicon.HealPage([]), Lexicon.HealPage([ItemRegistry.Get(ItemIds.LinenBandage)]), Lexicon.HealPage([.. Real]), Lexicon.Find("guide:heilen")! })
            foreach (var part in page.Parts)
            {
                if (part.Kind == PartKind.See)
                    foreach (string link in part.Lines) Assert.True(Lexicon.Find(link) is not null, $"Verweis auf {link} ins Leere");
                foreach (ushort id in part.Ids)
                    Assert.True(ItemRegistry.Exists(id) && Lexicon.ItemFor(id) is var item and not 0 && Lexicon.Find(Lexicon.ItemPageId(item)) is not null, $"Bild {id} ohne Seite");
            }

        // aus den Artikeln über Schaden, Kampf, Rüstung, Ruinen, Leben und die ersten Tage führt ein Verweis hierher
        foreach (string id in new[] { "guide:schaden", "guide:kampf", "guide:ruestung", "guide:ruinen", "guide:wetter", "guide:schlafen", "guide:erste-tage", "guide:getraenke" })
            Assert.True(Lexicon.Find(id)!.Parts.Any(p => p.Kind == PartKind.See && p.Lines.Contains("guide:heilen")), $"{id} verweist auf guide:heilen");
        // und der Artikel verweist zurück
        var back = Lexicon.Find("guide:heilen")!.Parts.Where(p => p.Kind == PartKind.See).SelectMany(p => p.Lines).ToList();
        foreach (string id in new[] { "guide:schaden", "guide:kampf", "guide:ruestung", "guide:ruinen" })
            Assert.True(back.Contains(id), $"guide:heilen verweist auf {id}");
    }

    [Test]
    public static void HealGuideStatesTheRules()
    {
        var text = string.Join("\n", Lexicon.Find("guide:heilen")!.Parts.Where(p => p.Kind is PartKind.Text or PartKind.List).SelectMany(p => p.Lines));
        foreach (string word in new[] { "rechte Maustaste", "verletzt", "sofort", "gleichmäßig", "häufen", "30 Sekunden", "Sättigung", "grünes Kreuz" })
            Assert.True(text.Contains(word), $"der Artikel sagt „{word}“");
        Assert.True(text.Contains($"{Healing.PoolCap:0} Lebenspunkte"), "die Grenze kommt aus Healing.PoolCap");
        Assert.True(Lexicon.Find("guide:heilen")!.Parts.Any(p => p.Kind == PartKind.Heading && p.Lines[0] == "Rat"), "ein Rat am Ende");
        Assert.True(Lexicon.Find("guide:steuerung")!.Parts.Any(p => p.Kind == PartKind.Table && p.Lines.Any(l => l.Contains("verarzten"))), "die Tastenübersicht nennt das Verarzten");
    }
}
