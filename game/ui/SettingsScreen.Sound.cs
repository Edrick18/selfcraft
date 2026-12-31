using System;
using System.Linq;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Language;
using Selfcraft.Game.Audio;

namespace Selfcraft.Game.Ui;

/// <summary>Reiter „Ton“: das Ausgabegerät. Welche es gibt, weiß erst der Rechner, deshalb steht es nicht in der Tabelle der Einstellungen.</summary>
public partial class SettingsScreen
{
    private const int DeviceLetters = 26; // mehr passt nicht zwischen die Pfeile
    private const double LookForDevices = 2; // Sekunden

    private VBoxContainer? _outputBox;
    private SettingRow? _outputRow;
    private string[] _devices = [];
    private double _deviceWait;

    /// <summary>Für den Probelauf: die Zeile mit dem Ausgabegerät und was sie zur Wahl stellt.</summary>
    public SettingRow OutputRow => _outputRow!;
    public string[] OutputDevices => _devices;

    private void AddOutput(VBoxContainer page)
    {
        page.AddChild(Heading("Ausgabe", first: false));
        page.AddChild(_outputBox = new VBoxContainer());
        FillOutput();
    }

    /// <summary>Die Liste neu, wenn ein Gerät dazugekommen oder weg ist. Ein gewähltes, das fehlt, bleibt stehen.</summary>
    private void FillOutput()
    {
        string wish = GameSettings.OutputDevice;
        string[] now = [.. AudioOutput.Devices];
        if (wish.Length > 0 && !now.Contains(wish)) now = [.. now, wish];
        if (_outputRow is not null && now.SequenceEqual(_devices)) return;
        _devices = now;
        bool focused = _outputRow?.HasFocus() == true;
        _outputRow?.QueueFree();
        _outputRow = new SettingRow("Ausgabegerät", ["wie Windows", .. now.Select(Short)], 0) { OwnValues = true };
        _outputRow.Chosen += step =>
        {
            GameSettings.OutputDevice = step == 0 ? "" : _devices[step - 1];
            AudioOutput.Step(double.PositiveInfinity);
            Touch.Play(Sound.WoodTap); // eine Probe aus dem neuen Gerät
        };
        _outputRow.Looked += ExplainOutput;
        _outputBox!.AddChild(_outputRow);
        ShowOutput();
        if (focused) _outputRow.GrabFocus();
    }

    private void ShowOutput() => _outputRow?.Show(GameSettings.OutputDevice is { Length: > 0 } wish ? Array.IndexOf(_devices, wish) + 1 : 0);

    private void LookAfterOutput(double delta)
    {
        if (Tab != Core.Client.OptionTab.Sound || _outputBox is null || (_deviceWait -= delta) > 0) return;
        _deviceWait = LookForDevices;
        FillOutput();
    }

    private static string Short(string device) => device.Length <= DeviceLetters ? device : device[..(DeviceLetters - 1)].TrimEnd() + "…";

    private void ExplainOutput()
    {
        _onOutput = true;
        (_normal.Visible, _note.Visible, _keyDefault.Visible, _clash.Visible) = (true, true, false, GameSettings.OutputDevice.Length > 0);
        _title.Text = "Ausgabegerät";
        _hint.Text = "Aus welchem Lautsprecher oder Kopfhörer das Spiel klingt. „Wie Windows“ geht mit, wenn du in Windows ein anderes Gerät wählst.";
        _cost.Text = "Wirkung auf die Bildrate: keine";
        _cost.AddThemeColorOverride("font_color", UiTheme.Good);
        _normal.Text = "Vorgabe: wie Windows";
        _note.Text = AudioOutput.Missing ? "Dieses Gerät ist gerade nicht da. So lange klingt das Spiel dort, wo Windows es vorgibt." : "";
        _clash.Text = GameSettings.OutputDevice; // der ganze Name, in der Zeile ist er gekürzt
        _clash.AddThemeColorOverride("font_color", UiTheme.InkSoft);
    }

    private bool _onOutput;
}
