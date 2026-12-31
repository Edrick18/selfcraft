using System;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Die Rezeptkarten (Herstellraster, Feuerstelle, Ofen, Maschine …) mit ihren anklickbaren Feldern, gemeinsam für die Rezeptanzeige im
/// Inventar und das Lexikon. <paramref name="shown"/> bekommt jedes Feld mit Bild (für den Namen unter der Maus),
/// <paramref name="clicked"/> den Klick darauf (wahr: rechte Maustaste).
/// </summary>
internal sealed class RecipeCards(Action<Control, ushort> shown, Action<ushort, bool> clicked)
{
    /// <summary>Wie viele Felder seit dem letzten Zurücksetzen als fehlend (rot) gezeichnet wurden.</summary>
    public int MissingMarks { get; set; }

    /// <summary>Womit man Rezepte an den Rand heftet; null: hier geht es nicht (Lexikon im Hauptmenü).</summary>
    public RecipePins? Pins { get; set; }

    /// <summary>
    /// Ein Rezept fürs Raster: 3×3 Zutaten, Pfeil, Ergebnis. Mit <paramref name="have"/> sind fehlende Zutaten rot; ohne (Lexikon)
    /// ist nichts markiert.
    /// </summary>
    public (PanelContainer Frame, VBoxContainer Box) Crafting(Recipe r, Inventory? have, string title)
    {
        var (frame, card) = CardBox(title, new RecipePin(r));
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 12);
        card.AddChild(row);
        var grid = new GridContainer { Columns = 3 };
        grid.AddThemeConstantOverride("h_separation", 3);
        grid.AddThemeConstantOverride("v_separation", 3);
        row.AddChild(grid);
        var missing = have is null ? new bool[r.Inputs.Length] : ItemCatalog.Missing(r, have);
        // Zutaten an ihren Platz (bei Rezepten mit Form wie im Raster), das Werkzeug als passendes Werkzeug aus dem Inventar oder Feuerstein
        var ids = new ushort[Recipes.GridSize];
        var counts = new int[Recipes.GridSize];
        var red = new bool[Recipes.GridSize];
        for (int i = 0; i < r.Inputs.Length; i++) { ids[r.SlotOf(i)] = r.Inputs[i]; counts[r.SlotOf(i)] = r.Amount(i); red[r.SlotOf(i)] = missing[i]; }
        for (int k = 0; k < r.Tools.Length; k++)
        {
            var kind = r.Tools[k];
            ushort tool = have?.Snapshot().FirstOrDefault(x => Recipes.Serves(x, kind)).Id ?? 0;
            if (tool == 0) tool = Recipes.ExampleTool(kind);
            ids[r.ToolCellOf(k)] = tool;
            red[r.ToolCellOf(k)] = have is not null && !have.Snapshot().Any(x => Recipes.Serves(x, kind));
        }
        for (int i = 0; i < Recipes.GridSize; i++)
            grid.AddChild(ItemCell(ids[i], Math.Max(1, counts[i]), red[i]));
        row.AddChild(new PaintedArrow(20, 15));
        row.AddChild(ItemCell(r.Output.Id, r.Output.Count, false, big: true));
        return (frame, card);
    }

    /// <summary>Feuerstelle, Brenngrube, Ofen oder Amboss: Zutat → Ergebnis, darunter was man dafür braucht und ein Hinweis.</summary>
    public Control Process(ProcessRecipe p, Inventory? have)
    {
        bool Lacks(ushort id, int count = 1) => have is not null && have.CountOf(id) < count;
        var (frame, card) = CardBox($"{p.StationName}: {p.Verb}", new RecipePin(p));
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 12);
        card.AddChild(row);
        // Erzbrocken: jede Sorte zählt, gezeigt wird die, von der am meisten da ist
        ushort[] sorts = Ores.ChunksLike(p.Input);
        ushort input = have is null ? p.Input : sorts.MaxBy(have.CountOf);
        row.AddChild(ItemCell(input, p.InputCount, have is not null && sorts.Sum(have.CountOf) < p.InputCount));
        if (p.ExtraCount > 0) row.AddChild(ItemCell(p.Extra, p.ExtraCount, Lacks(p.Extra, p.ExtraCount)));
        row.AddChild(new PaintedArrow(20, 15));
        row.AddChild(ItemCell(p.Output, p.OutputCount, false, big: true));
        if (p.StationBlock == BlockIds.Air)
        {
            // Klopfen, Formen und Handarbeit in der Welt: kein Block nötig, nur fester Boden und vielleicht ein Werkzeug
            if (p.Needs != 0) card.AddChild(Needs(ItemCell(p.Needs, 1, Lacks(p.Needs), small: true)));
            if (p.Note.Length > 0) card.AddChild(Note(p.Note));
            return frame;
        }
        var needs = Needs(ItemCell(p.StationBlock, 1, Lacks(p.StationBlock), small: true));
        if (p.Needs != 0) needs.AddChild(ItemCell(p.Needs, 1, Lacks(p.Needs), small: true));
        if (p.Fuel != 0) needs.AddChild(ItemCell(p.Fuel, p.FuelCount, Lacks(p.Fuel, p.FuelCount), small: true));
        if (p.NeedsFire) needs.AddChild(ItemCell(ItemIds.FireDrill, 1, Lacks(ItemIds.FireDrill), small: true));
        card.AddChild(needs);
        if (p.Note.Length > 0) card.AddChild(Note(p.Note));
        return frame;

        static HBoxContainer Needs(Control first)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 6);
            var label = new Label { Text = "Braucht:", VerticalAlignment = VerticalAlignment.Center };
            label.AddThemeFontSizeOverride("font_size", 14);
            row.AddChild(label);
            row.AddChild(first);
            return row;
        }
    }

    /// <summary>Feld mit Bild; rot, wenn es fehlt. Der Klick geht an den, dem die Karte gehört.</summary>
    public Control ItemCell(ushort id, int count, bool missing, bool big = false, bool small = false)
    {
        int size = big ? 54 : small ? 30 : 40;
        var cell = new Panel { CustomMinimumSize = new Vector2(size, size), MouseFilter = Control.MouseFilterEnum.Stop, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        cell.AddThemeStyleboxOverride("panel", missing ? UiTheme.SlotMissing : UiTheme.Slot);
        if (missing) MissingMarks++;
        if (id != 0)
        {
            int pad = small ? 3 : 5;
            var icon = new TextureRect
            {
                Texture = BlockMaterials.Icon(id),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = BlockMaterials.IconFilter(BlockMaterials.Icon(id)),
                Position = new Vector2(pad, pad),
                Size = new Vector2(size - 2 * pad, size - 2 * pad),
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            cell.AddChild(icon);
            if (count > 1)
            {
                var n = InventoryScreen.OutlinedLabel();
                n.Text = count.ToString();
                n.HorizontalAlignment = HorizontalAlignment.Right;
                n.Position = new Vector2(0, size - 22);
                n.Size = new Vector2(size - 3, 20);
                cell.AddChild(n);
            }
            shown(cell, id);
            cell.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
            cell.GuiInput += e =>
            {
                if (e is not InputEventMouseButton { Pressed: true } mb) return;
                if (mb.ButtonIndex is not (MouseButton.Left or MouseButton.Right)) return;
                cell.AcceptEvent();
                bool right = mb.ButtonIndex == MouseButton.Right;
                // Erst nach dem Klick neu aufbauen, das Feld selbst wird dabei entfernt.
                Callable.From(() => clicked(id, right)).CallDeferred();
            };
        }
        return cell;
    }

    private (PanelContainer Frame, VBoxContainer Box) CardBox(string title, RecipePin pin)
    {
        var frame = new PanelContainer();
        frame.AddThemeStyleboxOverride("panel", UiTheme.Card(12));
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 8);
        frame.AddChild(box);
        var t = new Label { Text = title };
        t.AddThemeFontOverride("font", UiFont.Heading);
        if (Pins is null)
        {
            box.AddChild(t);
            return (frame, box);
        }
        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 12);
        t.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        head.AddChild(t);
        head.AddChild(new PinButton(Pins, pin));
        box.AddChild(head);
        return (frame, box);
    }

    private static Label Note(string text)
    {
        var l = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(340, 0) };
        l.AddThemeFontSizeOverride("font_size", 15);
        return l;
    }
}
