using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Ui;

/// <summary>Markerfenster, Teil „Teilen“: an wen, und ab damit. Ist sonst niemand da und man in keiner Gruppe, fehlt die Zeile.</summary>
public partial class MarkWindow
{
    private HBoxContainer _share = null!;
    private OptionButton _receiver = null!;
    private IReadOnlyList<(string Text, MarkShare With, string Name)> _receivers = [];

    /// <summary>Den Marker so teilen, wie er gerade eingestellt ist.</summary>
    public event Action<MapMark, MarkShare, string>? Shared;

    public OptionButton ReceiverForTest => _receiver;

    private void BuildSharing(Container into)
    {
        into.AddChild(_share = new HBoxContainer { Visible = false });
        _share.AddThemeConstantOverride("separation", 6);
        _receiver = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, FocusMode = FocusModeEnum.None, ClipText = true, FitToLongestItem = false, CustomMinimumSize = new Vector2(0, 34) };
        _share.AddChild(_receiver);
        _share.AddChild(Act("Teilen", () =>
        {
            if (_receiver.Selected < 0 || _receiver.Selected >= _receivers.Count) return;
            var (_, with, name) = _receivers[_receiver.Selected];
            Shared?.Invoke(Draft with { Name = MarkRules.CleanName(Draft.Name) }, with, name);
        }));
    }

    /// <summary>Die Empfänger eintragen; wer schon gewählt ist, bleibt gewählt.</summary>
    public void OfferSharing(IReadOnlyList<(string Text, MarkShare With, string Name)> receivers)
    {
        var chosen = _receiver.Selected >= 0 && _receiver.Selected < _receivers.Count ? _receivers[_receiver.Selected] : default;
        _receivers = receivers;
        _receiver.Clear();
        for (int i = 0; i < receivers.Count; i++)
        {
            _receiver.AddItem(receivers[i].Text);
            if (receivers[i] == chosen) _receiver.Select(i);
        }
        _share.Visible = receivers.Count > 0;
    }
}
