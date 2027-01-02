using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Language;
using Selfcraft.Core.World;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game;

/// <summary>
/// Passt jeder Text an seinen Platz? Mit „English“, „LanguageLook“ oder (auf Deutsch) „TextFit“ in <c>--only</c> misst der Probelauf bei jedem Foto alle sichtbaren Texte: abgeschnitten, aus dem Feld oder
/// aus dem Bild geragt, übereinander. Was auffällt, steht in <c>texte.txt</c>, je Text einmal und mit dem Foto dazu, auch das Deutsche zum Vergleich.
/// </summary>
public partial class Probe
{
    /// <summary>Ein Text, wie er auf dem Bildschirm steht: sein Platz, das Feld darum und die Ebene.</summary>
    private readonly record struct Placed(Control Node, string Text, Rect2 At, Control? Field, ulong Layer);

    private readonly SortedDictionary<string, string> _misfits = new(StringComparer.Ordinal);
    private readonly HashSet<string> _english = new(StringComparer.Ordinal); // was auf Englisch auf dem Bildschirm stand
    private int _measured;

    private bool MeasuresTexts => Only is not null && (Want("English") || Want("TextFit") || Want(nameof(LanguageLook)));

    private void MeasureTexts(string shot)
    {
        var view = GetViewport().GetVisibleRect();
        var all = new List<Placed>();
        foreach (var c in AllBelow(GetTree().Root).OfType<Control>())
            if (c.GetViewport() == GetViewport() && c.IsVisibleInTree() && Opacity(c) > 0.1f && c.Size is { X: > 0, Y: > 0 } && Measure(c, shot) is { } text)
            {
                all.Add(text);
                if (!view.Grow(1).Encloses(text.At)) Misfit(shot, text, "ragt aus dem Bild");
            }
        _measured += all.Count;
        if (Lang.Current == GameLanguage.English) _english.UnionWith(all.Select(t => t.Text));
        foreach (var group in all.GroupBy(t => (t.Layer, t.Field?.GetInstanceId())))
        {
            var texts = group.ToList();
            for (int i = 0; i < texts.Count; i++)
                for (int k = i + 1; k < texts.Count; k++)
                {
                    var both = texts[i].At.Intersection(texts[k].At);
                    if (both.Size.X > 3 && both.Size.Y > 0.4f * Math.Min(texts[i].At.Size.Y, texts[k].At.Size.Y)) Misfit(shot, texts[i], $"liegt über „{Flat(texts[k].Text)}“");
                }
        }
    }

    private static string Flat(string text) => text.Replace("\n", "\\n");

    private void Misfit(string shot, Placed text, string what)
    {
        string key = $"{(Lang.Current == GameLanguage.English ? "en" : "de")}  {Flat(text.Text)}  [{text.Node.GetType().Name} in {text.Field?.GetType().Name ?? "-"}]  {what}";
        _misfits.TryAdd(key, shot);
    }

    /// <summary>Der Text eines Knotens in Bildpunkten des Fensters; null, wenn keiner zu sehen ist. Passt er schon in seinen Knoten nicht, wird das vermerkt.</summary>
    private Placed? Measure(Control c, string shot)
    {
        string text;
        Rect2 inside; // Platz der Schrift im Knoten
        Vector2 need;
        switch (c)
        {
            case Label l:
                text = Seen(l, l.Text);
                if (string.IsNullOrWhiteSpace(text)) return null;
                (Font font, int size) = l.LabelSettings is { } own ? (own.Font ?? l.GetThemeDefaultFont(), own.FontSize) : (l.GetThemeFont("font"), l.GetThemeFontSize("font_size"));
                var box = l.GetThemeStylebox("normal");
                inside = new Rect2(box.GetOffset(), l.Size - box.GetMinimumSize());
                if (l.AutowrapMode == TextServer.AutowrapMode.Off) need = new Vector2(text.Split('\n').Max(t => Wide(font, t, size)), l.GetLineCount() * l.GetLineHeight());
                else need = new Vector2(Math.Min(inside.Size.X, text.Split('\n').Max(t => Wide(font, t, size))), l.GetLineCount() * l.GetLineHeight());
                if (l is { TextOverrunBehavior: TextServer.OverrunBehavior.TrimEllipsis, AutoTranslateMode: Node.AutoTranslateModeEnum.Disabled }) need.X = Math.Min(need.X, inside.Size.X); // Namen der Spieler dürfen mit … enden
                inside = Aligned(inside, need, l.HorizontalAlignment, l.VerticalAlignment);
                break;
            case Button b:
                text = Seen(b, b.Text);
                if (string.IsNullOrWhiteSpace(text)) return null;
                var frame = b.GetThemeStylebox("normal");
                inside = new Rect2(frame.GetOffset(), b.Size - frame.GetMinimumSize());
                if (b.AutowrapMode != TextServer.AutowrapMode.Off) return null;
                need = new Vector2(text.Split('\n').Max(t => Wide(b.GetThemeFont("font"), t, b.GetThemeFontSize("font_size"))), text.Split('\n').Length * b.GetThemeFont("font").GetHeight(b.GetThemeFontSize("font_size")));
                inside = Aligned(inside, need, b.Alignment, VerticalAlignment.Center);
                break;
            case LineEdit e when e.Text.Length == 0:
                text = Seen(e, e.PlaceholderText);
                if (text.Length == 0) return null;
                var edge = e.GetThemeStylebox("normal");
                inside = new Rect2(edge.GetOffset(), e.Size - edge.GetMinimumSize());
                need = new Vector2(Wide(e.GetThemeFont("font"), text, e.GetThemeFontSize("font_size")), 0);
                break;
            case FillBar bar:
                text = Lang.Say((string)typeof(FillBar).GetField("_text", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(bar)!);
                if (text.Length == 0) return null;
                inside = new Rect2(Vector2.Zero, bar.Size);
                need = new Vector2(Wide(bar.GetThemeDefaultFont(), text, Math.Clamp((int)bar.Size.Y - 6, 9, 14)), 0);
                break;
            default: return null;
        }
        var turned = c.GetGlobalTransformWithCanvas();
        var at = turned * inside;
        // Wer rollt oder beschneidet, zeigt nur seinen Ausschnitt; ein Feld fasst den Text ein
        Control? field = null;
        bool rolls = false;
        for (Node? n = c is Button ? c : c.GetParent(); n is not null; n = n.GetParent())
        {
            if (n is not Control up) { if (n is CanvasLayer) break; continue; }
            var room = up.GetGlobalTransformWithCanvas() * new Rect2(Vector2.Zero, up.Size);
            if (up is ScrollContainer roll)
            {
                if (roll.HorizontalScrollMode == ScrollContainer.ScrollMode.Disabled && at.End.X > room.End.X + 1) Misfit(shot, new(c, text, at, field, 0), $"ragt {at.End.X - room.End.X:0} rechts aus der Liste");
                at = at.Intersection(room);
                rolls = true;
                if (at.Size.X < 1 || at.Size.Y < 0.5f * inside.Size.Y * turned.Scale.Y) return null; // herausgerollt
            }
            else if (up.ClipContents) at = at.Intersection(room);
            if (at.Size.X < 1 || at.Size.Y < 1) return null;
            if (field is null && up is Button or Panel or PanelContainer)
            {
                field = up;
                if (!rolls && !room.Grow(1).Encloses(at)) Misfit(shot, new(c, text, at, field, 0), $"ragt aus dem Feld: {at.Position.X - room.Position.X:0}/{at.Position.Y - room.Position.Y:0} bis {room.End.X - at.End.X:0}/{room.End.Y - at.End.Y:0}");
            }
        }
        var placed = new Placed(c, text, at, field, c.GetCanvasLayerNode()?.GetInstanceId() ?? 0);
        var size0 = c is Label q ? q.Size - q.GetThemeStylebox("normal").GetMinimumSize() : inside.Size;
        if (c is LineEdit or FillBar) size0 = inside.Size;
        else if (c is Button w) size0 = w.Size - w.GetThemeStylebox("normal").GetMinimumSize() - new Vector2(w.Icon is { } icon ? Math.Min(icon.GetWidth(), w.GetThemeConstant("icon_max_width") is > 0 and var most ? most : icon.GetWidth()) + w.GetThemeConstant("h_separation") : 0, 0);
        if (need.X > size0.X + 1.5f) Misfit(shot, placed, $"zu breit: {need.X:0} statt {size0.X:0}");
        if (c is Label p && need.Y > size0.Y + 3) Misfit(shot, placed, $"zu hoch: {need.Y:0} statt {size0.Y:0} ({p.GetVisibleLineCount()} von {p.GetLineCount()} Zeilen)");
        return placed;
    }

    private static float Wide(Font font, string text, int size) => font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;

    private static Rect2 Aligned(Rect2 room, Vector2 need, HorizontalAlignment across, VerticalAlignment down)
    {
        float x = across switch { HorizontalAlignment.Center => (room.Size.X - need.X) / 2, HorizontalAlignment.Right => room.Size.X - need.X, _ => 0 };
        float y = down switch { VerticalAlignment.Center => (room.Size.Y - need.Y) / 2, VerticalAlignment.Bottom => room.Size.Y - need.Y, _ => 0 };
        return new Rect2(room.Position + new Vector2(x, y), need);
    }

    private static float Opacity(CanvasItem c)
    {
        float seen = c.SelfModulate.A;
        for (Node? n = c; n is CanvasItem up; n = n.GetParent()) seen *= up.Modulate.A;
        return seen;
    }

    private void NoteMisfits()
    {
        // Selbst Gezeichnetes hat feste Plätze: die Erznotiz (200 breit, davor das Zeichen, dahinter die Kästchen)
        var font = _main.GetWindow().GetThemeDefaultFont();
        foreach (var kind in OreScan.Kinds)
            if (Wide(font, Lang.Say(kind.Name), 14) is > 84 and var wide) _misfits.TryAdd($"{(Lang.Current == GameLanguage.English ? "en" : "de")}  {Lang.Say(kind.Name)}  [OreNote]  zu breit: {wide:0} statt 84", "-");
        File.WriteAllLines(Path.Combine(_dir, "texte.txt"), _misfits.Select(m => $"{m.Key}  ({m.Value})"));
        Note($"Texte gemessen: {_measured}, auffällig {_misfits.Count}, siehe texte.txt");
    }
}
