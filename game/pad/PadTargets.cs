using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Client;

namespace Selfcraft.Game.Pad;

/// <summary>Eine Liste, die ihre Zeilen selbst zeichnet: Das Gamepad springt von Zeile zu Zeile.</summary>
public interface IPadRows
{
    int PadRowCount { get; }

    /// <summary>Lage einer Zeile in der Liste.</summary>
    Rect2 PadRow(int row);
}

/// <summary>Ein Fenster zum Blättern: LB und RB kurz angetippt. Falsch, wenn es hier gerade nichts zu blättern gibt.</summary>
public interface IPadPages
{
    bool PadPage(int by);
}

/// <summary>Ein Fenster, in dem der rechte Stick etwas anderes verschiebt als das Mausrad (die Karte). Falsch: Das Mausrad gilt.</summary>
public interface IPadPan
{
    bool PadPan(Vector2 pixels);
}

/// <summary>Ein Fenster, in dem beide Sticks eine Kamera führen (Fotomodus); der Zeiger geht dort nur mit dem Steuerkreuz. Falsch: Die Sticks gelten wie sonst.</summary>
public interface IPadCamera
{
    /// <summary><paramref name="move"/>: nach rechts und nach vorn; <paramref name="turn"/>: nach rechts und nach unten; <paramref name="lift"/>: +1 hoch, −1 runter.</summary>
    bool PadCamera(Vector2 move, Vector2 turn, float lift);

    /// <summary>Steht gerade nichts zum Bedienen da, ist auch kein Zeiger zu sehen.</summary>
    bool PadPointerHidden { get; }
}

/// <summary>Ein Fenster, das die Knöpfe selbst nimmt (die Klaviatur beim freien Spielen). Falsch: Sie gelten wie sonst. Der Menüknopf bleibt immer „zurück“.</summary>
public interface IPadKeys
{
    /// <summary><paramref name="higher"/>: RB ist dabei gehalten.</summary>
    bool PadKey(Selfcraft.Core.Client.PadButton button, bool down, bool higher);
}

/// <summary>
/// Sucht in allem, was gerade auf dem Bild steht, was sich bedienen lässt: Knöpfe, Felder, Zeilen, Textfelder. Kein Fenster muss dafür etwas anmelden. Was
/// unter einem anderen Fenster liegt, zählt nicht.
/// </summary>
public static class PadTargets
{
    /// <summary>Etwas zum Bedienen. <paramref name="Hidden"/>: aus dem Rollfeld <paramref name="Scroll"/> herausgerollt.</summary>
    public readonly record struct Target(Control Control, Rect2 Rect, ScrollContainer? Scroll, bool Hidden)
    {
        public PadArea Area => new(Rect.Position.X, Rect.Position.Y, Rect.Size.X, Rect.Size.Y);
    }

    private readonly record struct Cover(Control Control, Rect2 Rect, int Layer, int Order);

    /// <summary>Größer als dieser Teil des Bilds: ein Hintergrund (Karte, Fläche neben den Fenstern), kein Feld.</summary>
    private const float TooBig = 0.35f;

    public static List<Target> Find(Window window)
    {
        var found = new List<(Target Target, int Layer, int Order)>();
        var covers = new List<Cover>();
        var screen = window.GetVisibleRect();
        int order = 0;
        foreach (var child in window.GetChildren()) Walk(child, 0, screen, null, inRow: false);

        var open = new List<Target>(found.Count);
        foreach (var (target, layer, at) in found)
            if (target.Hidden || !Covered(target, layer, at)) open.Add(target);
        return open;

        void Walk(Node node, int layer, Rect2 clip, ScrollContainer? scroll, bool inRow)
        {
            if (node is Viewport or (Node3D and not GameSession) || node.IsQueuedForDeletion()) return;
            if (node is CanvasLayer canvas)
            {
                if (!canvas.Visible) return;
                layer = canvas.Layer;
            }
            else if (node is CanvasItem { Visible: false }) return;
            else if (node is Control control)
            {
                order++;
                var rect = control.GetGlobalRect();
                if (control.MouseFilter != Control.MouseFilterEnum.Ignore)
                {
                    covers.Add(new(control, rect.Intersection(clip), layer, order));
                    if (control is IPadRows rows)
                    {
                        for (int i = 0; i < rows.PadRowCount; i++)
                        {
                            var row = rows.PadRow(i);
                            Add(control, new Rect2(rect.Position + row.Position, row.Size), layer, clip, scroll);
                        }
                    }
                    else if (!inRow && rect.Size.X * rect.Size.Y < screen.Size.X * screen.Size.Y * TooBig && Usable(control)) Add(control, rect, layer, clip, scroll);
                }
                inRow |= control is Ui.SettingRow or Ui.RuleRow or Ui.KeyRow; // die Zeile ist das Feld, ihre Pfeile und Schalter gehören dazu
                if (control is ScrollContainer rolls) scroll = rolls;
                if (control is ScrollContainer || control.ClipContents) clip = clip.Intersection(rect);
            }
            int children = node.GetChildCount();
            for (int i = 0; i < children; i++) Walk(node.GetChild(i), layer, clip, scroll, inRow);
        }

        void Add(Control control, Rect2 rect, int layer, Rect2 clip, ScrollContainer? scroll)
        {
            if (rect.Size.X < 4 || rect.Size.Y < 4) return;
            bool hidden = !clip.HasPoint(rect.GetCenter());
            if (!hidden || scroll is not null) found.Add((new(control, rect, scroll, hidden), layer, order));
        }

        bool Covered(Target target, int layer, int at)
        {
            var center = target.Rect.GetCenter();
            foreach (var cover in covers)
                if ((cover.Layer > layer || cover.Layer == layer && cover.Order > at) && cover.Rect.HasPoint(center) && !target.Control.IsAncestorOf(cover.Control)) return true;
            return false;
        }
    }

    private static bool Usable(Control control) => control switch
    {
        BaseButton button => !button.Disabled,
        LineEdit or TextEdit or Slider => true,
        ScrollContainer or ScrollBar or Ui.FloatingWindow => false, // ein Fenster kommt auf Klick nach vorn, ein Feld ist es nicht
        _ => control.FocusMode == Control.FocusModeEnum.All
            || control.MouseDefaultCursorShape != Control.CursorShape.Drag && (TakesInput(control) || control.GetSignalConnectionList(Control.SignalName.GuiInput).Count > 0), // „Drag“: Titelbretter
    };

    private static readonly Dictionary<Type, bool> Listening = [];

    /// <summary>Nimmt eine eigene Klasse Klicks selbst entgegen (<see cref="Control._GuiInput"/>)?</summary>
    private static bool TakesInput(Control control)
    {
        var type = control.GetType();
        if (!Listening.TryGetValue(type, out bool own)) Listening[type] = own = type.GetMethod(nameof(Control._GuiInput), new[] { typeof(InputEvent) })?.DeclaringType != typeof(Control);
        return own;
    }

    /// <summary>Zeilen, an denen links und rechts etwas verstellt.</summary>
    public static bool Steps(Control control) => control is Ui.SettingRow or Ui.RuleRow or Slider;

    /// <summary>Wo der Zeiger auf einem Feld steht, wenn er dorthin springt; auf einer Zeile mit Schaltern über dem Namen, damit A nicht auf den Regler trifft.</summary>
    public static Vector2 Rest(Target target)
    {
        if (target.Control is Ui.SettingRow or Ui.RuleRow or Ui.KeyRow) return target.Rect.Position + target.Rect.Size * new Vector2(0.4f, 0.6f);
        var (x, y) = PadNav.Rest(target.Area);
        return new Vector2((float)x, (float)y);
    }
}
