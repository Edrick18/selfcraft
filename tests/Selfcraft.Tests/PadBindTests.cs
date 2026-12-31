using Selfcraft.Core.Client;
using Selfcraft.Core.Help;
using Selfcraft.Core.Lettering;

namespace Selfcraft.Tests;

/// <summary>Gamepad: Belegung, Ebenen der Schultertasten, Sticks, Zeiger und Knopfzeichen. Alles ohne Gerät und ohne Godot.</summary>
public static class PadBindTests
{
    private static PadBind P(PadButton button, PadLayer layer = PadLayer.None) => new(button, layer);

    private static string Said(PadState state, double delta = 0.01) => string.Join(" ", state.Step(delta).Select(p => $"{p.Bind.Write()}:{p.Phase}"));

    private static void Yes(bool holds, string what = "stimmt") => Assert.True(holds, what);

    private static void Same<T>(T expected, T actual, string what = "gleich") => Assert.Equal(expected, actual, what);

    // ---------------- Belegung ----------------

    [Test]
    public static void DefaultsAreFreeOfClashes()
    {
        var binds = new PadBindings();
        foreach (var a in KeyActions.All)
        {
            var bind = binds[a.Action];
            Same("", string.Join(", ", binds.Clashes(a.Action)), $"{a.Action}: die Vorgaben stören sich nicht");
            if (bind.Button != PadButton.None) Yes(PadBindings.CanBind(a.Action, bind), $"{a.Action}: die Vorgabe darf dorthin");
        }
        Same(0, binds.Changed);
    }

    /// <summary>Was keinen Knopf hat, muss das Fenster „Aktionen“ können: Es zeigt nur, was man nicht hält.</summary>
    [Test]
    public static void EveryActionCanBeReached()
    {
        var binds = new PadBindings();
        foreach (var a in KeyActions.All)
        {
            if (PadTable.OnStick(a.Action) || binds[a.Action].Button != PadButton.None) continue;
            Yes(!a.Held, $"{a.Action} hält man, sie braucht einen Knopf");
            Yes((a.Where & (BindWhere.Foot | BindWhere.Boat | BindWhere.Wagon)) != 0, $"{a.Action} steht im Fenster „Aktionen“");
        }
    }

    [Test]
    public static void BindsAreWrittenAndRead()
    {
        for (var button = PadButton.A; button <= PadButton.Menu; button++)
            foreach (var layer in Enum.GetValues<PadLayer>())
                Same(P(button, layer), PadBind.Read(P(button, layer).Write())!.Value);
        Same("lb+rb+up", P(PadButton.Up, PadLayer.Both).Write());
        foreach (string? nonsense in new[] { null, "", "lb+", "q", "A", "rb+lb+a", "leftstick", "12" }) Yes(PadBind.Read(nonsense) is null, $"„{nonsense}“ ist kein Knopf");

        var file = new Dictionary<string, string> { [KeyActions.Of(GameAction.Jump).Id] = "x", [KeyActions.Of(GameAction.Map).Id] = "Quark", [KeyActions.Of(GameAction.Attack).Id] = "lb", [KeyActions.Of(GameAction.Forward).Id] = "a" };
        var binds = PadBindings.Read(id => file.GetValueOrDefault(id));
        Same(P(PadButton.X), binds[GameAction.Jump]);
        Same(P(PadButton.View), binds[GameAction.Map], "Kaputtes bleibt bei der Vorgabe");
        Same(P(PadButton.RT), binds[GameAction.Attack], "was man hält, kann nicht auf eine Schultertaste");
        Same(1, binds.Changed);
        Yes(binds.Clashes(GameAction.Jump).Contains(GameAction.Reload), "doppelt belegt fällt auf");
        binds.ResetAll();
        Same(0, binds.Changed);
    }

    [Test]
    public static void SomeButtonsAreTaken()
    {
        Yes(!PadBindings.CanBind(GameAction.Forward, P(PadButton.A)), "Laufen gehört dem Stick");
        Yes(!PadBindings.CanBind(GameAction.Jump, P(PadButton.Menu)), "Menü ist die Pause");
        Yes(!PadBindings.CanBind(GameAction.Jump, P(PadButton.LeftStick)));
        Yes(!PadBindings.CanBind(GameAction.Jump, default));
        Yes(!PadBindings.CanBind(GameAction.Sneak, P(PadButton.View)), "View wirkt erst beim Loslassen");
        Yes(PadBindings.CanBind(GameAction.Sneak, P(PadButton.View, PadLayer.LB)));
        Yes(!PadBindings.CanBind(GameAction.Map, P(PadButton.LB, PadLayer.RB)), "Schultertasten sind selbst die Ebene");
        Yes(PadBindings.CanBind(GameAction.Map, P(PadButton.LB)));
        Yes(PadBindings.CanBind(GameAction.MouseFree, P(PadButton.View)), "schaltet um, wird nicht gehalten");
    }

    [Test]
    public static void CodesNeverMeanAKey()
    {
        var binds = new PadBindings();
        foreach (var a in KeyActions.All)
        {
            Yes(!PadCodes.Is(a.Default.Code), $"{a.Action}: Nummer einer Taste");
            Yes(PadCodes.Matches(PadCodes.Of(a.Action), a.Action, binds), $"{a.Action} gewählt im Fenster „Aktionen“");
        }
        foreach (int key in new[] { KeyCodes.Space, KeyCodes.Escape, KeyCodes.Enter, KeyCodes.Shift, KeyCodes.CharFirst }) Yes(!PadCodes.Is(key));
        int a1 = PadCodes.Of(P(PadButton.A));
        Same("Jump", string.Join(" ", KeyActions.All.Where(a => PadCodes.Matches(a1, a.Action, binds)).Select(a => a.Action)));
        Yes(!KeyActions.All.Any(a => PadCodes.Matches(PadCodes.Of(default(PadBind)), a.Action, binds)), "ohne Knopf passt nichts");
        binds.Set(GameAction.Jump, P(PadButton.A, PadLayer.RB));
        Yes(!PadCodes.Matches(a1, GameAction.Jump, binds));
    }

    // ---------------- Drücke ----------------

    [Test]
    public static void ShouldersTapAndLift()
    {
        var pad = new PadState();
        pad.Set(PadButton.LB, true);
        Same("", Said(pad), "eine Schultertaste wartet ab");
        pad.Set(PadButton.LB, false);
        Same("lb:Down lb:Up", Said(pad));

        pad.Set(PadButton.LB, true);
        pad.Set(PadButton.A, true);
        Same("lb+a:Down", Said(pad));
        pad.Set(PadButton.LB, false);
        Yes(pad.IsHeld(P(PadButton.A, PadLayer.LB)), "der Knopf bleibt auf seiner Ebene");
        pad.Set(PadButton.A, false);
        Same("lb+a:Up", Said(pad), "und die benutzte Schultertaste ist kein Antippen mehr");

        pad.Set(PadButton.RB, true);
        pad.Step(1);
        pad.Set(PadButton.RB, false);
        Same("", Said(pad), "lange gehalten und nichts gedrückt: nichts");

        pad.Set(PadButton.LB, true);
        pad.Set(PadButton.RB, true);
        pad.Set(PadButton.Up, true);
        Same("lb+rb+up:Down", Said(pad));
        pad.Release();
        Same("lb+rb+up:Up", Said(pad), "loslassen erzeugt kein Antippen");
        Same(PadLayer.None, pad.Layer);
    }

    [Test]
    public static void ViewIsMapOrMenu()
    {
        var pad = new PadState();
        pad.Set(PadButton.View, true);
        Same("", Said(pad, 0.1));
        pad.Set(PadButton.View, false);
        Same("view:Down view:Up", Said(pad));
        pad.Set(PadButton.View, true);
        Same("view:Long", Said(pad, 0.5));
        Same("", Said(pad, 0.5), "nur einmal");
        pad.Set(PadButton.View, false);
        Same("", Said(pad));
        pad.Set(PadButton.RB, true);
        pad.Set(PadButton.View, true);
        Same("rb+view:Down", Said(pad), "auf einer Ebene wirkt View sofort");
    }

    [Test]
    public static void HeldButtonsRepeatAndTriggersDoNotFlutter()
    {
        var pad = new PadState();
        pad.Set(PadButton.Down, true);
        Same("down:Down", Said(pad));
        Same("", Said(pad, 0.3));
        Same("down:Repeat", Said(pad, 0.12));
        Same("", Said(pad, 0.05));
        Same("down:Repeat", Said(pad, 0.06));
        Same("down:Repeat", Said(pad, 5), "nach einem langen Bild nur einmal");
        pad.Set(PadButton.Down, true);
        Same("", Said(pad, 0.01), "zweimal gemeldet ist einmal gedrückt");
        pad.Release();
        pad.Step(0);

        pad.SetTrigger(PadButton.RT, 0.4);
        Same("", Said(pad));
        pad.SetTrigger(PadButton.RT, 0.5);
        Same("rt:Down", Said(pad));
        pad.SetTrigger(PadButton.RT, 0.35);
        Same("", Said(pad), "zittert nicht um eine Schwelle");
        pad.SetTrigger(PadButton.RT, 0.2);
        Same("rt:Up", Said(pad));
    }

    // ---------------- Sticks ----------------

    [Test]
    public static void TheDeadZoneIsRoundAndTheEdgeIsFull()
    {
        Same((0.0, 0.0), PadStick.Shape(0.1, 0.1, 0.15, 1));
        Same((0.0, 0.0), PadStick.Shape(double.NaN, 0, 0.15, 1));
        var (x, y) = PadStick.Shape(0.7, 0.7, 0.15, 1);
        Yes(Math.Abs(Math.Sqrt(x * x + y * y) - 1) < 1e-9 && Math.Abs(x - y) < 1e-9, "schräg voll, nicht mehr als eins");
        double last = 0;
        for (double push = 0.16; push <= 1; push += 0.02)
        {
            double straight = PadStick.Shape(push, 0, 0.15, 1).X, soft = PadStick.Shape(push, 0, 0.15, 1.8).X;
            Yes(soft <= straight + 1e-12 && soft >= last, $"weich ist kleiner und steigt ({push:0.00})");
            last = soft;
        }
        Yes(PadStick.Shape(0.16, 0, 0.15, 1).X < 0.02, "hinter der toten Zone beginnt es bei null");
        Yes(PadStick.Shape(-0.6, 0, 0.15, 1.8).X < 0);
    }

    [Test]
    public static void SneakLatchesOnATapOnly()
    {
        var gait = new PadGait();
        void Do(double seconds, bool sneak, bool sprint = false, double stick = 0, bool tap = true, bool latch = true) => gait.Step(seconds, sneak, sprint, stick, tap, latch);
        Do(0.05, true);
        Yes(gait.Sneak);
        Do(0.05, false);
        Yes(gait.Sneak, "angetippt: bleibt an");
        Do(0.05, true);
        Do(0.05, false);
        Yes(!gait.Sneak, "noch einmal: aus");
        Do(0.2, true);
        Do(0.2, true);
        Do(0.05, false);
        Yes(!gait.Sneak, "gehalten: nur so lange");
        Do(0.05, true, tap: false);
        Do(0.05, false, tap: false);
        Yes(!gait.Sneak, "im Boot heißt es aussteigen und bleibt nie an");
        Do(0.05, true, tap: false);
        Do(0.05, false);
        Yes(!gait.Sneak, "auch nicht, wenn man beim Loslassen schon an Land steht");
        Do(0.05, true);
        Do(0.05, false);
        gait.Clear();
        Do(0.05, false);
        Yes(!gait.Sneak);
    }

    [Test]
    public static void SprintLastsUntilOneStands()
    {
        var gait = new PadGait();
        gait.Step(0.05, false, true, 1, true, true);
        gait.Step(0.05, false, false, 1, true, true);
        Yes(gait.Sprint);
        gait.Step(0.05, false, false, 0.1, true, true);
        Yes(gait.Sprint, "ein kurzer Richtungswechsel ist kein Stehen");
        gait.Step(0.2, false, false, 0, true, true);
        gait.Step(0.05, false, false, 1, true, true);
        Yes(!gait.Sprint);
        gait.Step(0.05, false, true, 1, true, false);
        Yes(gait.Sprint);
        gait.Step(0.05, false, false, 1, true, false);
        Yes(!gait.Sprint, "mit „Rennen per Antippen“ merkt sich das Spiel selbst, dass gerannt wird");
    }

    // ---------------- Zeiger ----------------

    /// <summary>Ein Fenster wie das Inventar: 10 Spalten, 3 Reihen, darunter mit Abstand die Leiste; rechts ein breiter Knopf.</summary>
    private static List<PadArea> Slots()
    {
        var all = new List<PadArea>();
        for (int row = 0; row < 4; row++)
        for (int column = 0; column < 10; column++)
            all.Add(new PadArea(100 + column * 50, 100 + row * 50 + (row == 3 ? 20 : 0), 46, 46));
        all.Add(new PadArea(640, 110, 200, 34));
        return all;
    }

    [Test]
    public static void TheCrossWalksEverySlot()
    {
        var f = Slots();
        for (int row = 0; row < 4; row++)
        for (int column = 0; column < 10; column++)
        {
            int i = row * 10 + column;
            if (column < 9) Same(i + 1, PadNav.Next(f[i], f, 1, 0), $"rechts von {i}");
            if (column > 0) Same(i - 1, PadNav.Next(f[i], f, -1, 0), $"links von {i}");
            if (row < 3) Same(i + 10, PadNav.Next(f[i], f, 0, 1), $"unter {i}");
            if (row > 0) Same(i - 10, PadNav.Next(f[i], f, 0, -1), $"über {i}");
        }
        Same(40, PadNav.Next(f[9], f, 1, 0), "am Rand weiter zum Knopf");
        Same(9, PadNav.Next(f[40], f, -1, 0), "und zurück");
        Same(-1, PadNav.Next(f[0], f, -1, 0));
        Same(-1, PadNav.Next(f[0], [], 1, 0));
    }

    [Test]
    public static void ThePointerSnaps()
    {
        var f = Slots();
        Same((0, 123.0, 123.0), PadNav.Snap(110, 141, f, 40)!.Value, "in die Mitte des Felds");
        Same(1, PadNav.Snap(149, 120, f, 40)!.Value.Field, "aus der Lücke auf das nächste");
        Yes(PadNav.Snap(20, 20, f, 40) is null, "weit weg bleibt er stehen");
        var wide = PadNav.Snap(700, 112, f, 40)!.Value;
        Same((40, 700.0, 127.0), wide, "auf einem breiten Knopf nur in der Höhe");
        foreach (var field in f)
        {
            var (x, y) = PadNav.Rest(field);
            Yes(field.Has(x, y), "die Ruhestelle liegt im Feld");
        }
        // Ein Knopf in einer Zeile geht vor
        Same(1, PadNav.Snap(150, 20, [new(0, 0, 300, 40), new(140, 5, 30, 30)], 40)!.Value.Field);
    }

    // ---------------- Zeichen und Texte ----------------

    [Test]
    public static void EveryButtonHasItsOwnGlyph()
    {
        foreach (var cut in new[] { LetterCut.Text, LetterCut.Heading })
        {
            var font = new LetterFont(cut);
            foreach (bool playStation in new[] { false, true })
            {
                var shapes = new HashSet<string>();
                for (var button = PadButton.A; button <= PadButton.Cross; button++)
                {
                    char c = PadGlyphs.Char(button, playStation);
                    var glyph = font.Find(c);
                    Yes(PadGlyphs.Is(c) && glyph is { Outlines.Count: > 0, Advance: > 0 }, $"{button} ist gezeichnet");
                    Yes(shapes.Add(string.Join("|", glyph!.Outlines.Select(o => string.Join(";", o.Select(n => $"{n.At.X:0},{n.At.Y:0}"))))), $"{button} sieht aus wie ein anderer");
                }
            }
        }
        Yes(!PadGlyphs.Is('A'));
    }

    [Test]
    public static void HintsFollowTheDevice()
    {
        string keyboard = KeyTexts.Of(GameAction.Inventory), filled = KeyTexts.Fill("Drücke ~inventory~, ~slots~ oder ~wheel~.");
        try
        {
            int before = KeyTexts.Version;
            KeyTexts.UsePad(PadStyle.Xbox);
            Yes(KeyTexts.Version != before, "alle Anzeigen schreiben neu");
            Same(PadGlyphs.Char(PadButton.Y, false).ToString(), KeyTexts.Of(GameAction.Inventory));
            Same(PadGlyphs.Char(PadButton.LB, false) + "+" + PadGlyphs.Char(PadButton.A, false), KeyTexts.Of(GameAction.Sit));
            Same("", KeyTexts.Short(GameAction.Slot1), "zwei Schultertasten passen nicht in die Ecke");
            Yes(!KeyTexts.Fill("~inventory~ ~slots~ ~wheel~ ~forward~ ~chatalt~").Contains('~'));
            Same(KeyTexts.Of(PadButton.LeftStick), KeyTexts.Fill("~forward~ ~left~ ~back~ ~right~"), "vier Richtungen, ein Stick");
            Yes(KeyTexts.OnPad("mit Umschalt: hinstellen").Contains(PadGlyphs.Char(PadButton.B, false)));
            KeyTexts.UsePad(PadStyle.PlayStation);
            Same(PadGlyphs.Char(PadButton.Y, true).ToString(), KeyTexts.Of(GameAction.Inventory));
        }
        finally
        {
            KeyTexts.UsePad(PadStyle.Xbox);
            KeyTexts.UsePad(PadStyle.None);
        }
        Same(keyboard, KeyTexts.Of(GameAction.Inventory));
        Same(filled, KeyTexts.Fill("Drücke ~inventory~, ~slots~ oder ~wheel~."));
        Same("mit Umschalt: hinstellen", KeyTexts.OnPad("mit Umschalt: hinstellen"));
    }

    [Test]
    public static void TheLexiconNamesEveryButton()
    {
        var page = Lexicon.Find("guide:gamepad");
        Yes(page is not null, "Seite „Gamepad“");
        string text = string.Join("\n", page!.Parts.SelectMany(p => p.Lines).Select(KeyTexts.Fill));
        Yes(!text.Contains("~pad"), "alle Knöpfe eingesetzt");
        for (var button = PadButton.A; button <= PadButton.Cross; button++)
            Yes(text.Contains(PadGlyphs.Char(button, false)), $"{button} kommt vor");
        var binds = new PadBindings();
        foreach (var a in KeyActions.All)
            if (binds[a.Action].Button != PadButton.None && a.Action is not (GameAction.Hold or GameAction.Headlamp or GameAction.Net or GameAction.Seat or GameAction.BoatLamp
                or GameAction.RepeatRecipe or GameAction.Sort or GameAction.FlySlowerFine or GameAction.FlyFasterFine or GameAction.ChatWindow or GameAction.Coordinates or GameAction.Debug or GameAction.BigScreenshot))
                Yes(text.Contains(KeyTexts.Of(binds[a.Action])), $"{a.Action} steht auf der Seite");
    }

    [Test]
    public static void TheDeviceNameChoosesTheGlyphs()
    {
        foreach (string name in new[] { "PS5 Controller", "PS4 Controller", "Sony DualSense", "DUALSHOCK 4", "Wireless Controller" })
            Same(PadStyle.PlayStation, PadOptions.StyleOf(PadOptions.GlyphsAuto, name), name);
        foreach (string? name in new[] { "Xbox Series Controller", "XInput Gamepad", "Xbox Wireless Controller", "8BitDo", "", null })
            Same(PadStyle.Xbox, PadOptions.StyleOf(PadOptions.GlyphsAuto, name), name ?? "namenlos");
        Same(PadStyle.Xbox, PadOptions.StyleOf(PadOptions.GlyphsXbox, "PS5 Controller"));
        Same(PadStyle.PlayStation, PadOptions.StyleOf(PadOptions.GlyphsPlayStation, "Xbox"));
    }
}
