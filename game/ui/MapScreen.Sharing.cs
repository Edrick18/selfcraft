using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Ui;

/// <summary>Große Karte, Teil Marker teilen: Angebote über der Liste, das Fenster fremder Marker und „Teilen“ im Fenster der eigenen.</summary>
public partial class MapScreen
{
    private VBoxContainer _offers = null!;
    private SharedMarkCard? _card;
    private int _offersVersion = -1, _offersRoom, _shareFor;
    private PlayerListMsg? _shareList;

    public SharedMarkCard? SharedMarkCardForTest => _card;
    public Control OffersForTest => _offers;

    private void BuildSharing(Control into)
    {
        into.AddChild(_offers = new VBoxContainer { Visible = false });
        _offers.AddThemeConstantOverride("separation", 6);
    }

    private void StepSharing()
    {
        int room = Math.Clamp((int)(_side.Size.Y - 180) / 115, 1, 3); // unter den Zetteln bleibt Platz für die Liste
        if (_offersVersion != _client.MarksVersion || _offersRoom != room)
        {
            _offersRoom = room;
            FillOffers();
        }
        if (_card is { } card && SharedMarks.Find(_client, card.Id) is null) CloseCard();
        // die Empfänger stehen erst da, wenn der Server die Spielerliste geschickt hat
        if (_markWindow is { } w && w.Draft.Id > 0 && (_shareFor != w.Draft.Id || _shareList != _client.PlayerList))
        {
            (_shareFor, _shareList) = (w.Draft.Id, _client.PlayerList);
            w.OfferSharing(Receivers());
        }
    }

    /// <summary>Wem man einen Marker geben kann: jedem anderen, der da ist, und den eigenen Gruppen, einmal oder auf Dauer.</summary>
    private List<(string Text, MarkShare With, string Name)> Receivers()
    {
        var to = new List<(string, MarkShare, string)>();
        if (_client.PlayerList is not { } list) return to;
        foreach (var r in list.Rows)
            if (r.Id != _client.PlayerId) to.Add(($"Spieler {r.Name}", MarkShare.Player, r.Name));
        foreach (string group in list.Rows.FirstOrDefault(r => r.Id == _client.PlayerId)?.Groups ?? [])
        {
            to.Add(($"Gruppe {group}, einmal", MarkShare.Group, group));
            to.Add(($"Gruppe {group}, auf Dauer", MarkShare.GroupForGood, group));
        }
        return to;
    }

    private void ShareFrom(MarkWindow w)
    {
        _client.AskPlayerList();
        _shareFor = 0;
        w.Shared += (mark, with, name) =>
        {
            if (_client.Marks.FirstOrDefault(m => m.Id == mark.Id) != mark) _client.ChangeMark(mark); // so, wie er gerade im Fenster steht
            _client.ShareMark(mark, with, name);
            CloseMarkWindow();
        };
    }

    /// <summary>Ein Zettel je Angebot, über der Liste; am Knopf „Marker“ steht, wie viele warten.</summary>
    private void FillOffers()
    {
        _offersVersion = _client.MarksVersion;
        foreach (var old in _offers.GetChildren())
        {
            _offers.RemoveChild(old);
            old.QueueFree();
        }
        var waiting = SharedMarks.Of(_client).Where(s => s.Offer is not null).ToList();
        _offers.Visible = waiting.Count > 0;
        _listButton.Text = waiting.Count > 0 ? $"Marker ({waiting.Count} neu)" : "Marker";
        foreach (var source in waiting.Take(_offersRoom)) _offers.AddChild(Slip(source));
        if (waiting.Count > _offersRoom) _offers.AddChild(new Label { Text = $"und {waiting.Count - _offersRoom} weitere", HorizontalAlignment = HorizontalAlignment.Center });
    }

    private PanelContainer Slip(SharedMarks.Source source)
    {
        var slip = new PanelContainer { Theme = UiTheme.Paper };
        slip.AddThemeStyleboxOverride("panel", UiTheme.Card(8));
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 4);
        slip.AddChild(box);
        var m = source.Mark;
        var top = new Button { Text = m.Shown, Icon = MapMarkPainter.Icon(m.Icon, m.Rgb, 24), Alignment = HorizontalAlignment.Left, Flat = true, ClipText = true, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 28) };
        foreach (string state in (string[])["font_color", "font_hover_color", "font_pressed_color"]) top.AddThemeColorOverride(state, UiTheme.Ink);
        top.Pressed += () =>
        {
            GoTo(m.X + 0.5, m.Z + 0.5);
            _flash = 1.5;
            _big.Hover = m.Id;
        };
        box.AddChild(Speech.Own(top));
        var from = new Label { Text = source.From, ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        from.AddThemeColorOverride("font_color", UiTheme.InkSoft);
        box.AddChild(from);
        var row = new HBoxContainer { Theme = UiTheme.Window };
        row.AddThemeConstantOverride("separation", 6);
        box.AddChild(row);
        foreach (var (text, keep) in new[] { ("Behalten", true), ("Ablehnen", false) })
        {
            var b = new Button { Text = text, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, FocusMode = Control.FocusModeEnum.None };
            b.Pressed += () => _client.AnswerMark(source.Offer!, keep);
            row.AddChild(b);
        }
        return slip;
    }

    /// <summary>Fremde Marker haben ihr eigenes Fenster; falsch: Es ist ein eigener.</summary>
    private bool OpenCard(MapMark mark)
    {
        if (SharedMarks.Find(_client, mark.Id) is not { } source) return false;
        CloseMarkWindow();
        var card = _card = new SharedMarkCard(source);
        void Do(GroupMarkEdit edit)
        {
            _client.EditGroupMark(source.Group!, edit);
            CloseCard();
        }
        void Answer(bool keep)
        {
            _client.AnswerMark(source.Offer!, keep);
            CloseCard();
        }
        card.Kept += () => { if (source.Offer is null) Do(GroupMarkEdit.Keep); else Answer(true); };
        card.Refused += () => { if (source.Offer is null) Do(GroupMarkEdit.Hide); else Answer(false); };
        card.Removed += () => Do(GroupMarkEdit.Remove);
        card.Changed += () =>
        {
            CloseCard();
            OpenMarkWindow(source.Mark);
        };
        card.Dismissed += CloseCard;
        _root.AddChild(card);
        PlaceBeside(card, mark);
        return true;
    }

    private bool SaveShared(MapMark mark)
    {
        if (SharedMarks.Find(_client, mark.Id)?.Group is { } group) _client.EditGroupMark(group, GroupMarkEdit.Change, mark);
        return mark.Id < 0;
    }

    private bool RemoveShared(MapMark mark)
    {
        if (SharedMarks.Find(_client, mark.Id)?.Group is { } group) _client.EditGroupMark(group, GroupMarkEdit.Remove);
        return mark.Id < 0;
    }

    private void CloseCard()
    {
        if (_card is not { } card) return;
        _card = null;
        card.QueueFree();
    }

    /// <summary>Neben den Marker, ganz auf den Bildschirm.</summary>
    private void PlaceBeside(Control window, MapMark mark)
    {
        window.ResetSize();
        var size = window.GetCombinedMinimumSize();
        var at = _canvas.GlobalPosition + View.ToScreen(mark.X + 0.5, mark.Z + 0.5);
        var screen = _root.Size;
        float left = at.X + 28 + size.X <= screen.X - 8 ? at.X + 28 : at.X - 28 - size.X;
        window.GlobalPosition = new Vector2(Math.Clamp(left, 8, Math.Max(8, screen.X - size.X - 8)), Math.Clamp(at.Y - size.Y / 2, 8, Math.Max(8, screen.Y - size.Y - 8))).Round();
    }
}
