using Selfcraft.Core.Client;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Einstellungen des Spielers: Tabelle, Qualitätsstufen und das Lesen alter Dateien.</summary>
public static class GameOptionsTests
{
    [Test]
    public static void TheTableIsSound()
    {
        var all = GameOptions.All;
        Assert.Equal(all.Length, all.Select(o => o.ToString()).Distinct().Count(), "Schlüssel einmalig");
        Assert.Equal(all.Length, all.Select(o => (o.Tab, o.Name)).Distinct().Count(), "Namen je Reiter einmalig");
        var declared = typeof(GameOptions).GetFields().Concat(typeof(ComfortOptions).GetFields()).Where(f => f.FieldType == typeof(GameOption)).Select(f => (GameOption)f.GetValue(null)!).ToList();
        Assert.True(declared.All(all.Contains) && declared.Count == all.Length, "Jede Einstellung steht in der Liste");
        foreach (var o in all)
        {
            Assert.True(o.Name.Length is > 0 and <= 24, $"{o}: Name „{o.Name}“");
            Assert.True(o.Hint.EndsWith('.') && o.Hint.Length is > 15 and < 330, $"{o}: Erklärung ({o.Hint.Length} Zeichen)");
            Assert.True(o.Steps.Length > 1 && o.Steps.All(s => s.Text.Length is > 0 and <= 18), $"{o}: Texte der Stufen");
            Assert.True(o.Steps.Zip(o.Steps.Skip(1)).All(p => p.First.Value < p.Second.Value), $"{o}: Stufen aufsteigend");
            Assert.Equal(o.Steps.Length, o.Steps.Select(s => s.Text).Distinct().Count(), $"{o}: Texte verschieden");
            Assert.True(o.Steps.Any(s => s.Value == o.Default), $"{o}: Die Vorgabe {o.Default} ist keine Stufe");
            Assert.True(o.Steps[o.Nearest(o.Default)].Value == o.Default, $"{o}: nächste Stufe");
        }
        // Was zusammengehört, steht beisammen
        foreach (var tab in all.GroupBy(o => o.Tab))
        {
            var runs = tab.Select(o => o.Heading).Aggregate(new List<string>(), (list, h) => { if (list.LastOrDefault() != h) list.Add(h); return list; });
            Assert.Equal(runs.Count, runs.Distinct().Count(), $"{tab.Key}: Überschriften");
        }
    }

    [Test]
    public static void ValuesAreAlwaysSteps()
    {
        var v = new OptionValues();
        Assert.Equal(8.0, v[GameOptions.ViewDistance], "Vorgabe");
        v[GameOptions.ViewDistance] = 99;
        Assert.Equal((double)ViewRange.Max, v[GameOptions.ViewDistance], "zu weit wird die größte");
        v[GameOptions.ViewDistance] = double.NaN;
        Assert.Equal(8.0, v[GameOptions.ViewDistance], "Unsinn wird die Vorgabe");
        v[GameOptions.MasterVolume] = 0.8f; // so genau stand es bisher in der Datei
        Assert.True(v.IsDefault(GameOptions.MasterVolume), "eine einfache Kommazahl trifft die Stufe");
        Assert.Equal("80 %", v.Step(GameOptions.MasterVolume).Text, "Text");
        Assert.Equal("256 Blöcke", new OptionValues().Step(GameOptions.ViewDistance).Text, "Sichtweite in Blöcken");
        v[GameOptions.FarLand] = 5000;
        Assert.Equal("4096 Blöcke", v.Step(GameOptions.FarLand).Text, "Fernsicht nur in ihren Stufen");
        v[GameOptions.FarLand] = 0;
        Assert.Equal("aus", v.Step(GameOptions.FarLand).Text, "ohne Fernsicht");
        Assert.True(GameOptions.FarLand.Steps.All(s => s.Value <= FarLand.MaxDistance), "weiter gibt es keine Kacheln");
        Assert.True(GameOptions.FarDetail.Steps.All(s => s.Value <= FarLand.MaxSharpness), "feiner gibt es keine Kacheln");
        var copy = v.Copy();
        copy[GameOptions.Fov] = 90;
        Assert.True(copy[GameOptions.Fov] == 90 && v[GameOptions.Fov] == 75, "Die Abschrift steht für sich");
    }

    [Test]
    public static void PresetsCoverEverythingThatCosts()
    {
        Assert.True(QualityPresets.Table.All(r => r.Values.Length == QualityPresets.Names.Length), "jede Zeile hat jede Stufe");
        foreach (var (option, column) in QualityPresets.Table)
        {
            Assert.True(option.Tab == OptionTab.Graphics, $"{option}: nur Grafik");
            Assert.True(column.All(c => option.Steps.Any(s => s.Value == c)), $"{option}: Zahl ist keine Stufe");
            Assert.True(column.Zip(column.Skip(1)).All(p => p.First <= p.Second), $"{option}: höhere Stufe, nicht weniger");
            Assert.Equal(option.Default, column[QualityPresets.Default], $"{option}: „Hoch“ ist die Vorgabe");
        }
        var missing = GameOptions.All.Where(o => o.Tab == OptionTab.Graphics && o.Cost >= FrameCost.Medium && QualityPresets.Table.All(r => r.Option != o)).Select(o => o.Name);
        Assert.Equal("", string.Join(", ", missing), "Was viel kostet, gehört in die Qualitätsstufen");
        Assert.Equal("Hoch", QualityPresets.Names[QualityPresets.Default], "Name der Vorgabe");
    }

    [Test]
    public static void PresetsAreRecognized()
    {
        var v = new OptionValues();
        Assert.Equal("Hoch", QualityPresets.NameOf(v), "ohne eigene Wahl");
        for (int level = 0; level < QualityPresets.Names.Length; level++)
        {
            QualityPresets.Apply(level, v);
            Assert.Equal(level, QualityPresets.Match(v), QualityPresets.Names[level]);
        }
        QualityPresets.Apply(QualityPresets.Default, v);
        v[GameOptions.Fov] = 90;
        v[GameOptions.Upscaler] = GameOptions.Fsr2;
        Assert.Equal("Hoch", QualityPresets.NameOf(v), "Sichtfeld und Hochrechnen gehören nicht dazu");
        v[GameOptions.Shadows] = 2;
        Assert.Equal(QualityPresets.Own, QualityPresets.NameOf(v), "eine Zeile verstellt");
        Assert.Equal(QualityPresets.Default, QualityPresets.Nearest(v), "am nächsten liegt noch „Hoch“");
        v[GameOptions.Shadows] = GameOptions.HighShadows;
        Assert.Equal("Hoch", QualityPresets.NameOf(v), "zurückgestellt");
    }

    [Test]
    public static void OldFilesKeepTheirMeaning()
    {
        double? shadows = null, level = null;
        OptionValues Read() => OptionValues.Read((section, key) => (section, key) switch
        {
            ("graphics", "shadows") => shadows,
            ("graphics", "shadow_level") => level,
            ("audio", "volume") => 0.35f,
            ("graphics", "view_distance") => 12,
            _ => null,
        });
        Assert.Equal((double)GameOptions.HighShadows, Read()[GameOptions.Shadows], "nichts eingestellt");
        foreach (var (old, now) in new[] { (0, "aus"), (1, "niedrig"), (2, "hoch") })
        {
            shadows = old;
            Assert.Equal(now, Read().Step(GameOptions.Shadows).Text, $"alte Zahl {old}");
        }
        level = 5;
        var all = Read();
        Assert.Equal("sehr hoch", all.Step(GameOptions.Shadows).Text, "Die neue Zahl geht vor");
        Assert.Equal("35 %", all.Step(GameOptions.MasterVolume).Text, "Lautstärke");
        Assert.Equal(12, all.Int(GameOptions.ViewDistance), "Sichtweite");
    }

    [Test]
    public static void DependentOptionsRest()
    {
        var v = new OptionValues();
        Assert.True(!GameOptions.Upscaler.Applies(v) && !GameOptions.Sharpness.Applies(v), "bei voller Auflösung ist nichts hochzurechnen");
        v[GameOptions.RenderScale] = 0.5;
        Assert.True(GameOptions.Upscaler.Applies(v) && GameOptions.Sharpness.Applies(v), "halbe Auflösung");
        v[GameOptions.Upscaler] = GameOptions.Bilinear;
        Assert.True(!GameOptions.Sharpness.Applies(v), "ohne FSR kein Nachschärfen");
        v[GameOptions.WindowMode] = GameOptions.Fullscreen;
        Assert.True(!GameOptions.WindowSize.Applies(v), "ganzer Bildschirm: keine Fenstergröße");
    }

    [Test]
    public static void TheUiAlwaysFits()
    {
        Assert.Equal(1.0, GameOptions.FittingUi(2, 1280, 720), "kleines Fenster");
        Assert.Equal(1.25, GameOptions.FittingUi(2, 1600, 900), "Fenster der Vorgabe");
        Assert.Equal(2.0, GameOptions.FittingUi(2, 2560, 1440), "großer Bildschirm");
        Assert.Equal(1.0, GameOptions.FittingUi(1, 800, 500), "nie von selbst kleiner als gewohnt");
        Assert.Equal(0.75, GameOptions.FittingUi(0.75, 1600, 900), "kleiner geht immer");
        foreach (var step in GameOptions.WindowSize.Steps)
        {
            int height = (int)step.Value;
            Assert.Equal($"{GameOptions.WidthFor(height)} × {height}", step.Text, "Breite zur Höhe");
        }
    }
}
