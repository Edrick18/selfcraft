using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Lettering;
using Selfcraft.Game.Ui;
using Book = Selfcraft.Core.Help.Lexicon;

namespace Selfcraft.Game;

/// <summary>
/// Schrift der Oberfläche (Schritt „UiFont“): beide Schnitte in allen Größen auf Holz und Pergament neben der eingebauten Schrift, jedes Zeichen groß,
/// ein Stück Lexikon, dazu gemessen, ob Zeilen höher oder Texte breiter werden als vorher.
/// </summary>
public partial class Probe
{
    private static readonly int[] FontSizes = [13, 14, 15, 16, 20, 23, 32];

    private async Task UiFontPages()
    {
        var watch = Stopwatch.StartNew();
        Font text = UiFont.Text, heading = UiFont.Heading, oldText = ThemeDB.FallbackFont, oldHeading = new FontVariation { BaseFont = ThemeDB.FallbackFont, VariationEmbolden = 0.7f };
        Note($"Beide Schriften gebaut und geladen in {watch.Elapsed.TotalMilliseconds:0} ms");
        FontHeights(text, oldText);
        FontWidths("Text", text, oldText, 15);
        FontWidths("Überschrift", heading, oldHeading, 23);
        FontForms(heading);
        foreach (char c in new[] { (char)0xE9, (char)0x65E5 }) if (!text.HasChar(c) && !oldText.HasChar(c)) Note($"  „{c}“ kommt vom System");

        var window = GetWindow();
        var whole = window.Size;
        var layer = new CanvasLayer { Layer = 100 };
        AddChild(layer);
        foreach (var size in RuleScreens)
        {
            window.Size = size;
            await FontPage(layer, $"schrift_1_groessen_{size.X}", FontSizesPage(text, heading, oldText, oldHeading));
            await FontPage(layer, $"schrift_2_lexikon_{size.X}", FontLexiconPage(text, heading, oldText, oldHeading));
        }
        await FontPage(layer, "schrift_3_zeichen_text", FontCharsPage(text));
        await FontPage(layer, "schrift_4_zeichen_ueberschrift", FontCharsPage(heading));
        layer.QueueFree();
        window.Size = whole;
        await Seconds(0.3);
    }

    private async Task FontPage(CanvasLayer layer, string name, Control page)
    {
        page.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(page);
        await Seconds(0.4);
        Shot(name);
        page.QueueFree();
        await Frame();
    }

    private static Label FontLine(Font font, string text, int size, Color ink, bool wrap = false)
    {
        var l = new Label { Text = text, AutowrapMode = wrap ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off, ClipText = !wrap };
        l.AddThemeFontOverride("font", font);
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", ink);
        return l;
    }

    private static HBoxContainer FontHalves(Func<Color, Control> fill)
    {
        var both = new HBoxContainer();
        both.AddThemeConstantOverride("separation", 0);
        foreach (bool wood in new[] { true, false })
        {
            var half = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            half.AddThemeStyleboxOverride("panel", wood ? UiTheme.Frame(16) : UiTheme.Parchment(16));
            half.AddChild(fill(wood ? UiTheme.Light : UiTheme.Ink));
            both.AddChild(half);
        }
        return both;
    }

    /// <summary>Je Größe eine Zeile neu, darunter dieselbe in der eingebauten Schrift; links Text, rechts Überschrift.</summary>
    private static Control FontSizesPage(Font text, Font heading, Font oldText, Font oldHeading) => FontHalves(ink =>
    {
        var list = new VBoxContainer();
        list.AddThemeConstantOverride("separation", 0);
        foreach (int size in FontSizes)
        {
            string line = size < 20 ? "Umschalt halten und mit Trockengras rechts oben auf einen festen Block klicken. „Größe“ 0123456789"
                : size < 32 ? "Weißer Kalkputz, Überleben, 1 250 °C" : "Größe, Heiltrank 27";
            string head = size < 20 ? "Neue Welt · Überleben · Größe · Heiltrank · Kupferspitzhacke × 12" : "Neue Welt · Quelle · Wasserrad";
            list.AddChild(FontLine(text, line, size, ink));
            list.AddChild(FontLine(oldText, line, size, ink));
            list.AddChild(FontLine(heading, head, size, ink));
            list.AddChild(FontLine(oldHeading, head, size, ink));
        }
        list.AddChild(FontLine(heading, "Selfcraft", 64, ink));
        return list;
    });

    /// <summary>Ein Absatz, Gegenstände mit Zahlen und Knöpfe: links neu, rechts wie bisher.</summary>
    private static Control FontLexiconPage(Font text, Font heading, Font oldText, Font oldHeading)
    {
        var page = Book.Guides.First(p => p.Parts.Any(q => q.Kind == PartKind.Text) && p.Parts.Any(q => q.Kind == PartKind.List));
        string prose = page.Parts.First(p => p.Kind == PartKind.Text).Lines[0], steps = string.Join("\n", page.Parts.First(p => p.Kind == PartKind.List).Lines.Take(3));
        var both = new HBoxContainer();
        both.AddThemeConstantOverride("separation", 0);
        foreach (bool now in new[] { true, false })
        {
            Font body = now ? text : oldText, head = now ? heading : oldHeading;
            var half = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            half.AddThemeStyleboxOverride("panel", UiTheme.Frame(18));
            var list = new VBoxContainer { Theme = UiTheme.Window };
            var plate = UiTheme.TitlePlate(page.Title);
            plate.GetChild<Label>(0).AddThemeFontOverride("font", head);
            list.AddChild(plate);
            var sheet = new PanelContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
            sheet.AddThemeStyleboxOverride("panel", UiTheme.Parchment(16));
            var words = new VBoxContainer();
            words.AddChild(FontLine(head, "Bauen und heizen", 18, UiTheme.Ink));
            words.AddChild(FontLine(body, prose, 15, UiTheme.Ink, true));
            words.AddChild(FontLine(body, steps, 14, UiTheme.InkSoft, true));
            var table = new GridContainer { Columns = 4 };
            table.AddThemeConstantOverride("h_separation", 28);
            foreach (string cell in "Gegenstand|Menge|brennt|wird bis|Holzkohle|1|111 s|1 100 °C|Steinkohle|24|96 s|1 180 °C|Eichenbretter|128|14 s|700 °C|Trockengras|1 064|8 s|600 °C".Split('|'))
            {
                var l = FontLine(table.GetChildCount() < 4 ? head : body, cell, 15, UiTheme.Ink);
                l.ClipText = false;
                if (table.GetChildCount() % 4 > 0) l.HorizontalAlignment = HorizontalAlignment.Right;
                table.AddChild(l);
            }
            words.AddChild(table);
            sheet.AddChild(words);
            list.AddChild(sheet);
            var row = new HBoxContainer();
            foreach (string name in new[] { "Neue Welt", "Welt laden", "Mehrspieler", "Charakter", "Beenden" })
            {
                var b = new Button { Text = name, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 40) };
                b.AddThemeFontOverride("font", head);
                b.AddThemeFontSizeOverride("font_size", 16);
                row.AddChild(b);
            }
            list.AddChild(row);
            half.AddChild(list);
            both.AddChild(half);
        }
        return both;
    }

    private static Control FontCharsPage(Font font)
    {
        var sheet = new PanelContainer();
        sheet.AddThemeStyleboxOverride("panel", UiTheme.Parchment(24));
        sheet.AddChild(FontLine(font, string.Join(" ", LetterShapes.Chars.Where(c => c > ' ')), 64, UiTheme.Ink, true));
        return sheet;
    }

    /// <summary>Zeilen dürfen nicht höher werden, sonst passen Listen und Fenster nicht mehr.</summary>
    private void FontHeights(Font now, Font before)
    {
        foreach (int size in FontSizes.Append(64))
        {
            float a = now.GetHeight(size), b = before.GetHeight(size);
            if (a != b || now.GetAscent(size) != before.GetAscent(size)) Fail($"Zeilenhöhe bei {size}: {a} (Oberkante {now.GetAscent(size)}) statt {b} ({before.GetAscent(size)})");
        }
    }

    /// <summary>Greifen Ersetzung und Unterschneidung auch in der Engine? Gefragt sind die Nummern der Zeichen, die sie wirklich zeichnet.</summary>
    private void FontForms(Font heading)
    {
        var server = TextServerManager.GetPrimaryInterface();
        long[] Numbers(string text)
        {
            var line = server.CreateShapedText();
            server.ShapedTextAddString(line, text, heading.GetRids(), 32);
            long[] numbers = [.. server.ShapedTextGetGlyphs(line).Select(g => g["index"].AsInt64())];
            server.FreeRid(line);
            return numbers;
        }
        foreach (string pair in new[] { "ll", "ss", "ee", "nn", "tt" })
            if (Numbers(pair) is not [var first, var second] || first == second) Fail($"„{pair}“ in Überschriften: beide Buchstaben haben dieselbe Form");
        float Wide(string s) => heading.GetStringSize(s, HorizontalAlignment.Left, -1, 64).X;
        if (Wide("To") > Wide("T") + Wide("o") - 2) Fail($"„To“ rückt in der Engine nicht zusammen ({Wide("To")} statt {Wide("T")} + {Wide("o")})");
        Note($"Formen in „Quelle“: {string.Join(" ", Numbers("Quelle"))}; „To“ bei 64: {Wide("T") + Wide("o") - Wide("To"):0.0} näher");
    }

    /// <summary>Alle Namen und das ganze Lexikon in beiden Schriften vermessen.</summary>
    private void FontWidths(string what, Font now, Font before, int size)
    {
        float Wide(Font font, string s) => font.GetStringSize(s, HorizontalAlignment.Left, -1, size).X;
        var names = ItemRegistry.All.Select(i => i.Name).Concat(Book.Guides.Select(p => p.Title)).Distinct().Where(n => n.Length > 0).ToList();
        var worst = names.Where(n => Wide(before, n) > 60).Select(n => (Name: n, By: Wide(now, n) / Wide(before, n) - 1)).OrderByDescending(n => n.By).ToList();
        double list = names.Sum(n => Wide(now, n)) / names.Sum(n => Wide(before, n)) - 1;
        var lines = Book.Guides.SelectMany(p => p.Parts).Where(p => p.Kind is PartKind.Text or PartKind.List).SelectMany(p => p.Lines).ToList();
        double prose = lines.Sum(l => (double)Wide(now, l)) / lines.Sum(l => (double)Wide(before, l)) - 1;
        Note($"{what} bei {size}: {names.Count} Namen {list * 100:+0.0;-0.0;0.0} %, {lines.Count} Absätze {prose * 100:+0.0;-0.0;0.0} %; am stärksten „{worst[0].Name}“ {worst[0].By * 100:+0.0;-0.0;0.0} %, "
            + $"„{worst[1].Name}“ {worst[1].By * 100:+0.0;-0.0;0.0} %; am wenigsten „{worst[^1].Name}“ {worst[^1].By * 100:+0.0;-0.0;0.0} %");
        var grown = names.Select(n => (Name: n, By: Wide(now, n) - Wide(before, n))).MaxBy(n => n.By);
        Note($"  Namen über 3 % breiter: {worst.Count(n => n.By > 0.03)} von {worst.Count}; in Bildpunkten am meisten „{grown.Name}“ mit {grown.By:0.0}");
        if (list > 0.03 || prose > 0.03) Fail($"{what}: Texte werden mehr als 3 % breiter");
    }
}
