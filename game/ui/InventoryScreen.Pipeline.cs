using System;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Language;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>Teil des Inventarfensters für das Paket Pipeline: Flüssigkeiten im Lagerfenster und die Einstellungen an Ein- und Auslass, Sende- und Empfangsstation.</summary>
public partial class InventoryScreen
{
    /// <summary>Klick auf eine Flüssigkeit im Lager: füllt das Gefäß am Mauszeiger oder gießt es aus; ohne Gefäß holt er eines. Falsch: ein gewöhnliches Fach.</summary>
    private bool ClickLiquid(TerminalEntry e, InputEventMouseButton mb)
    {
        if (!Barrels.IsLiquid(e.ItemId)) return false;
        bool one = mb.ButtonIndex == MouseButton.Right;
        if (!_client.Cursor.IsEmpty && !Scoops.Is(_client.Cursor)) _client.TerminalClick(0, 0, one ? 1 : 0);
        else if (!_client.Cursor.IsEmpty) _client.TerminalClick(e.ItemId, 0, one ? 4 : 3, e.Extra);
        else _client.TerminalClick(e.ItemId, 0, one ? 1 : mb.ShiftPressed ? 2 : 0, e.Extra);
        return true;
    }

    /// <summary>Was ein Klick auf die leere Fläche tut: Im Reiter der Flüssigkeiten läuft ein volles Gefäß aus (3, 4), sonst kommt es als Ding ins Lager.</summary>
    private int StoreButton(bool one) => _terminalTab == ItemCategory.Liquid && Scoops.Is(_client.Cursor) && !Scoops.IsEmptyOne(_client.Cursor) ? one ? 4 : 3 : one ? 1 : 0;

    /// <summary>Was es am Lager in Litern gibt, zählt in der Rezeptanzeige als voller Eimer, soweit leere da sind.</summary>
    private static ItemStack AsBuckets(TerminalEntry e, int empties)
    {
        int n = (int)Math.Min(empties, Math.Min(e.Count, 10_000) / Barrels.BucketLiters);
        return n > 0 ? Barrels.Bucket(e.ItemId, Barrels.BucketLiters).WithCount(n) : ItemStack.Empty;
    }

    /// <summary>Für den Probelauf: diesen Reiter des Lagers zeigen.</summary>
    public void ShowTabForProbe(ItemCategory tab)
    {
        _terminalTab = tab;
        Refresh();
    }

    private void PipelineSettings(ContainerMsg c)
    {
        if (c.Kind == PipeIds.TapBox)
        {
            bool outlet = PipeIds.TapOf(_client.World.GetBlock(c.Pos)) == TapKind.Outlet;
            string name = c.Setting != 0 && ItemRegistry.Exists((ushort)c.Setting) ? Barrels.LiquidName((ushort)c.Setting) : outlet ? "nichts" : "alles";
            Chooser("Flüssigkeit:", name, (ushort)c.Setting, step => _client.SetPipe(PipeSetting.Liquid, step));
            if (!outlet || c.Setting == 0) return;
            Line();
            Steps("Füllen bis", $"{c.Setting2} l", [-50, -10, -1, 1, 10, 50], step => _client.SetPipe(PipeSetting.Liters, step));
        }
        else if (c.Kind == PipeIds.SenderBox)
        {
            Chooser("Ziel:", c.Label.Length > 0 ? c.Label : "jede Empfangsstation", 0, step => _client.SetPipe(PipeSetting.Target, step), own: c.Label.Length > 0);
            Line();
            _settingsBox.AddChild(Wide(SmallNote("Aus dem Lager:"), 120));
            _settingsBox.AddChild(SmallButton("Sorte vom Mauszeiger", () => _client.ContainerSetting(SettingKey.OutputItem, 0)));
            if (c.Setting == 0 || !ItemRegistry.Exists((ushort)c.Setting)) return;
            _settingsBox.AddChild(Picture((ushort)c.Setting));
            Steps("", $"{c.Setting2}", [-64, -8, -1, 1, 8, 64], step => _client.ContainerSetting(SettingKey.OutputAmount, step));
        }
        else if (c.Kind == PipeIds.ReceiverBox)
        {
            _settingsBox.AddChild(SmallNote("Name:"));
            var edit = new LineEdit { Text = c.Label, MaxLength = Signs.PerLine, CaretBlink = true, ContextMenuEnabled = false, CustomMinimumSize = new Vector2(220, 34) };
            void Save() { if (edit.Text.Trim().Length > 0 && edit.Text != c.Label) _client.SetPipe(PipeSetting.Name, 0, edit.Text); }
            edit.TextSubmitted += _ => edit.ReleaseFocus();
            edit.FocusExited += Save;
            _settingsBox.AddChild(edit);
        }
    }

    /// <summary>Im Umbruch der Einstellungen eine neue Zeile.</summary>
    private void Line() => _settingsBox.AddChild(new Control { CustomMinimumSize = new Vector2(9 * (SlotSize + 4), 2) });

    private static T Wide<T>(T control, float wide) where T : Control
    {
        control.CustomMinimumSize = new Vector2(wide, 32);
        return control;
    }

    private static TextureRect Picture(ushort id)
    {
        var icon = new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, CustomMinimumSize = new Vector2(32, 32) };
        icon.ShowIcon(ArmorUi.Icon(new ItemStack(id, 1), null));
        return icon;
    }

    /// <summary>Zurück, was gerade gilt, weiter.</summary>
    private void Chooser(string what, string now, ushort picture, Action<int> step, bool own = false)
    {
        _settingsBox.AddChild(Wide(SmallNote(what), 90));
        _settingsBox.AddChild(Wide(SmallButton("<", () => step(-1)), 36));
        if (picture != 0) _settingsBox.AddChild(Picture(picture));
        var name = SmallNote(now);
        if (own) Speech.Own(name); // der Name, den ein Spieler vergeben hat
        name.AddThemeColorOverride("font_color", UiTheme.Light);
        name.AutowrapMode = TextServer.AutowrapMode.Off;
        name.HorizontalAlignment = HorizontalAlignment.Center;
        _settingsBox.AddChild(Wide(name, 190));
        _settingsBox.AddChild(Wide(SmallButton(">", () => step(1)), 36));
    }

    private void Steps(string what, string now, int[] steps, Action<int> step)
    {
        if (what.Length > 0) _settingsBox.AddChild(Wide(SmallNote(what), 90));
        foreach (int by in steps)
        {
            if (by > 0 && by == Array.Find(steps, s => s > 0))
            {
                var value = SmallNote(now);
                value.AddThemeColorOverride("font_color", UiTheme.Light);
                value.HorizontalAlignment = HorizontalAlignment.Center;
                _settingsBox.AddChild(Wide(value, 64));
            }
            _settingsBox.AddChild(Wide(SmallButton(by > 0 ? $"+{by}" : $"−{-by}", () => step(by)), 42));
        }
    }
}
