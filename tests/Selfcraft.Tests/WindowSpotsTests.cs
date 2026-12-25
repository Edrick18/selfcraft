using Selfcraft.Core.Client;

namespace Selfcraft.Tests;

/// <summary>Nebenfenster suchen sich einen freien Platz: Gepäck, Rüstung und Figur bleiben zu sehen, Verschobenes bleibt stehen. Maße wie im Spiel gemessen.</summary>
public static class WindowSpotsTests
{
    private static readonly (float W, float H)[] Screens = [(1920, 1080), (1600, 900), (1280, 720)];

    /// <summary>Inventar mit vier großen Rucksäcken; daneben die Rüstung mit der Figur.</summary>
    private static readonly MainWindow Pack = new(930, 680, Dear: [new(20, 80, 570, 580), new(600, 180, 310, 480)]);

    /// <summary>Behälter mit so vielen Feldern: Titelbrett, Zeile über den Feldern (bricht unter sechs Spalten um) und das Raster.</summary>
    private static SideWindow Box(int slots, bool info = true)
    {
        int most = slots <= 4 ? slots : slots <= 16 ? 4 : slots <= 24 ? 6 : 8;
        return new([.. Enumerable.Range(0, Math.Max(1, most - 3)).Select(less => most - less)
            .Select(c => (Math.Max(285f, 36 + 56 * c), 88 + 56f * ((slots + c - 1) / c) + (info ? c < 6 ? 52 : 28 : 0)))]);
    }

    private static ScreenRect Big(WindowPlan p, MainWindow main) => new(p.MainX, p.MainY, main.W * MathF.Min(main.Fit, p.Scale), main.H * MathF.Min(main.Fit, p.Scale));

    private static void Check(WindowPlan p, MainWindow main, (float W, float H) view, string what)
    {
        Assert.True(p.Clear, $"{what}: alles hat Platz");
        var all = p.Sides.Select(s => s.At).Append(Big(p, main)).ToArray();
        for (int i = 0; i < all.Length; i++)
        {
            Assert.True(all[i].X >= 7.9f && all[i].Y >= 7.9f && all[i].Right <= view.W - 7.9f && all[i].Bottom <= view.H - 7.9f, $"{what}: Fenster {i} liegt ganz im Bild ({all[i]})");
            for (int j = i + 1; j < all.Length; j++) Assert.Equal(0f, all[i].Shared(all[j]), $"{what}: Fenster {i} und {j} liegen nebeneinander");
        }
    }

    /// <summary>Eins nach dem anderen öffnen, wie im Spiel: Jedes kennt, was schon steht.</summary>
    private static List<(SideWindow Window, WindowPlan Plan)> OpenAll((float W, float H) view, MainWindow main, params SideWindow[] boxes)
    {
        var done = new List<(SideWindow, WindowPlan)>();
        var open = new List<SideWindow>();
        float scale = 1;
        foreach (var box in boxes)
        {
            open.Add(box);
            var plan = WindowSpots.Arrange(view.W, view.H, main, open, scale);
            scale = plan.Scale;
            for (int i = 0; i < open.Count; i++) open[i] = open[i] with { Now = (plan.Sides[i].At, plan.Sides[i].Size), Wish = false, Share = plan.Sides[i].Chosen ? open[i].Share : null };
            done.Add((open[^1], plan));
        }
        return done;
    }

    [Test]
    public static void FourContainersCoverNothing()
    {
        foreach (var view in Screens)
        {
            SideWindow[][] sets = [[Box(27), Box(27), Box(27), Box(5, false)], [Box(27), Box(27), Box(27), Box(27)], [Box(16), Box(10, false), Box(27), Box(12, false)], [Box(5, false), Box(27), Box(27), Box(27)]];
            foreach (var boxes in sets)
            {
                int n = 0;
                foreach (var (_, plan) in OpenAll(view, Pack, boxes)) Check(plan, Pack, view, $"{view.W} × {view.H}, {++n} von {string.Join("/", boxes.Select(b => b.Sizes[0].H))}");
            }
        }
        // im großen Bild ist genug Platz: nichts wird kleiner, und was steht, bleibt beim Öffnen des nächsten stehen
        var steps = OpenAll(Screens[0], Pack, Box(27), Box(27), Box(27), Box(27));
        Assert.True(steps.All(s => s.Plan.Scale == 1), "bei 1920 bleibt alles in voller Größe");
        for (int n = 1; n < steps.Count; n++)
            Assert.True(steps[n].Plan.Sides.Take(n).Select(s => s.At).SequenceEqual(steps[n - 1].Plan.Sides.Select(s => s.At)), $"Fenster {n + 1} schiebt bei 1920 keines weg");
        Assert.Equal(1f, OpenAll(Screens[2], Pack, Box(27))[0].Plan.Scale, "eine Truhe passt auch bei 1280 in voller Größe daneben");
    }

    [Test]
    public static void WhatThePlayerMovedStays()
    {
        foreach (var view in Screens)
        {
            // die erste Truhe von Hand unten rechts über die Rüstung gezogen: Das war Absicht
            var steps = OpenAll(view, Pack, Box(27));
            var moved = steps[0].Window with { Share = (1, 1), Now = (WindowSpots.AtShare(view.W, view.H, 484, 340, (1, 1)), 0) };
            var plan = WindowSpots.Arrange(view.W, view.H, Pack, [moved, Box(27), Box(27)]);
            Assert.True(plan.Sides[0].Chosen && !plan.Sides[1].Chosen, "nur das eine ist gewählt");
            Assert.True(MathF.Abs(plan.Sides[0].At.Right - (view.W - 8)) < 0.6f && MathF.Abs(plan.Sides[0].At.Bottom - (view.H - 8)) < 0.6f, $"{view.W}: bleibt unten rechts ({plan.Sides[0].At})");
            if (plan.Scale == 1) Assert.Equal(moved.Now!.Value.At, plan.Sides[0].At, $"{view.W}: keinen Punkt verrückt");
            for (int i = 1; i < 3; i++) Assert.Equal(0f, plan.Sides[0].At.Shared(plan.Sides[i].At), $"{view.W}: neue liegen nicht darauf");
        }
        // auch mitten im Bild und wenn alles andere neu geordnet wird
        var (w, h) = Screens[0];
        var kept = Box(27) with { Share = (0.3f, 0.8f), Now = (WindowSpots.AtShare(w, h, 484, 340, (0.3f, 0.8f)), 0) };
        var full = WindowSpots.Arrange(w, h, Pack, [kept, Box(27), Box(27), Box(27)]);
        Assert.Equal(kept.Now!.Value.At, full.Sides[0].At, "verschoben bleibt verschoben");
        // das große Fenster ebenso
        var left = Pack with { Share = (0, 0.5f) };
        foreach (var box in new[] { 1, 2, 3, 4 })
        {
            var plan = WindowSpots.Arrange(w, h, left, [.. Enumerable.Repeat(Box(27), box)]);
            Assert.Equal(8f, plan.MainX, "das Inventar bleibt links");
            Check(plan, left, Screens[0], $"Inventar links, {box} Truhen");
        }
    }

    [Test]
    public static void TheLastPlaceCountsOnlyWhileItIsFree()
    {
        var (w, h) = Screens[0];
        var chest = Box(27) with { Share = (1, 0), Wish = true };
        var first = WindowSpots.Arrange(w, h, Pack, [chest]);
        Assert.True(first.Sides[0].Chosen, "dorthin, wo diese Art zuletzt stand");
        Assert.True(MathF.Abs(first.Sides[0].At.Right - (w - 8)) < 0.6f && first.Sides[0].At.Y == 8, "oben rechts");
        var there = chest with { Wish = false, Now = (first.Sides[0].At, first.Sides[0].Size) };
        var second = WindowSpots.Arrange(w, h, Pack, [there, chest]);
        Assert.True(!second.Sides[1].Chosen, "dort steht schon eine");
        Assert.Equal(first.Sides[0].At, second.Sides[0].At, "die erste bleibt");
        Assert.Equal(0f, second.Sides[1].At.Shared(second.Sides[0].At) + second.Sides[1].At.Shared(Big(second, Pack)), "die zweite steht frei");
    }

    [Test]
    public static void TheLastPlaceNeverHidesTheMainWindow()
    {
        // Beim letzten Mal zog der Spieler die Truhe über das Inventar. Beim nächsten Öffnen, auch am Herd und zu zweit, steht sie wieder frei
        var stove = new MainWindow(745, 760, Dear: [new(20, 60, 560, 690), new(580, 60, 150, 690)]);
        foreach (var view in Screens)
        foreach (var main in new[] { Pack, stove })
        foreach (var share in new[] { (0.72f, 0.3f), (0.5f, 0.5f), (0.6f, 0.9f) })
        {
            var chest = Box(27) with { Share = share, Wish = true };
            var fitting = main with { Fit = MathF.Min(1, (view.H - 60) / main.H) };
            var plan = WindowSpots.Arrange(view.W, view.H, fitting, [chest, chest]);
            Check(plan, fitting, view, $"{view.W}: zwei Truhen, zuletzt bei {share}");
        }
        // zwei zugleich an denselben freien Platz: Einer bekommt ihn
        var corner = Box(27) with { Share = (1, 0), Wish = true };
        var both = WindowSpots.Arrange(1920, 1080, Pack, [corner, corner]);
        Assert.True(both.Sides[0].Chosen && !both.Sides[1].Chosen, "nur eine steht dort");
        Check(both, Pack, Screens[0], "zwei zugleich");
    }

    [Test]
    public static void WithoutRoomGearAndPackAreCoveredLast()
    {
        // Bei 1280 mit aufgeschlagener Rezeptanzeige füllt das Inventar fast das ganze Bild: Daneben passen keine vier Truhen
        var (w, h) = Screens[2];
        var broad = new MainWindow(1348, 700, 0.93f, Dear: Pack.Dear);
        var plan = WindowSpots.Arrange(w, h, broad, [Box(27), Box(27), Box(27), Box(27)]);
        Assert.True(!plan.Clear, "es geht nicht ganz ohne");
        float k = MathF.Min(0.93f, plan.Scale);
        float hidden = plan.Sides.Sum(s => Pack.Dear!.Sum(d => s.At.Shared(new(plan.MainX + d.X * k, plan.MainY + d.Y * k, d.W * k, d.H * k)))) / Pack.Dear!.Sum(d => d.W * d.H * k * k);
        Assert.True(hidden < 0.35f, $"von Gepäck und Rüstung ist höchstens ein Drittel verdeckt ({hidden:0.00})");
        for (int i = 0; i < 4; i++)
            for (int j = i + 1; j < 4; j++) Assert.Equal(0f, plan.Sides[i].At.Shared(plan.Sides[j].At), "aber nicht übereinander");
        foreach (var (at, _, _) in plan.Sides) Assert.True(at.X >= 7.9f && at.Y >= 7.9f && at.Right <= w - 7.9f && at.Bottom <= h - 7.9f, "im Bild");
        // ein übergroßes Fenster (Lager) darf nichts zum Absturz bringen
        var store = new MainWindow(1500, 1000, 0.7f);
        Assert.True(WindowSpots.Arrange(w, h, store, [Box(27), Box(27), Box(27), Box(27)]).Sides.Length == 4, "vier Plätze");
    }

    [Test]
    public static void ClosingOneLeavesTheOthersAndTheSearchIsQuick()
    {
        var (w, h) = Screens[0];
        var steps = OpenAll(Screens[0], Pack, Box(27), Box(27), Box(27), Box(27));
        var all = steps[^1].Plan.Sides.Select((s, i) => Box(27) with { Now = (s.At, s.Size) }).ToList();
        for (int gone = 0; gone < 4; gone++)
        {
            var rest = all.Where((_, i) => i != gone).ToList();
            var plan = WindowSpots.Arrange(w, h, Pack, rest);
            Assert.True(plan.Sides.Select(s => s.At).SequenceEqual(rest.Select(r => r.Now!.Value.At)), $"Fenster {gone + 1} zu: Die anderen stehen, wo sie standen");
            Check(plan, Pack, Screens[0], "nach dem Schließen");
        }
        double least = double.MaxValue; // der schnellste von zwanzig Läufen: Die anderen misst man mit, was der Rechner sonst gerade tut
        for (int i = 0; i < 20; i++)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            WindowSpots.Arrange(1280, 720, new MainWindow(1348, 700, 0.93f, Dear: Pack.Dear), [Box(27), Box(24), Box(26), Box(20)]); // sucht alles ab und findet nichts
            least = Math.Min(least, clock.Elapsed.TotalMilliseconds);
        }
        Assert.True(least < 40, $"schlimmste Suche {least:0.0} ms");
    }
}
