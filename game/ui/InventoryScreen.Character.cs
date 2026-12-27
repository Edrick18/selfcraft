using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Charakterfenster (Taste C) nach dem Vorbild von Vintage Story, ein eigenes Fenster neben dem Inventar: die drehbare Figur, links davon Rüstung
/// (Kopf, Körper, Beine) und Nebenhand, rechts die Kleidung mit der Stirnlampe, darunter die Schutzwerte; daneben die Körperwerte
/// (<see cref="CharacterSheet"/>) und unten Datum, Luft und Regen. Beide Fenster können offen sein, man zieht die Stücke von einem ins andere.
/// Das Fenster liegt in derselben Fläche wie die Nebenfenster, lässt sich am Titelbrett verschieben und merkt sich seinen Platz.
/// </summary>
public partial class InventoryScreen
{
    private const string CharacterPlace = "character";

    private FloatingWindow _character = null!;
    private bool _mainOpen, _characterOpen;
    private (float X, float Y)? _characterShare; // vom Spieler gewählter Platz (Anteil des freien Bilds)
    private bool _characterWish;                 // er stammt vom letzten Mal: gilt nur, wenn dort nichts steht
    private bool _characterPlaced;               // hat seinen Platz, seit es offen ist

    private FigureView _figure = null!;
    private Label _armorLabel = null!;
    private SlotView _offHand = null!;
    private readonly List<SlotView> _armor = new(); // Rüstung und Kleidung, in der Reihenfolge der Felder am Körper
    private readonly List<Label> _sheetValues = new();
    private readonly List<FillBar> _foodBars = new();
    private Label _dateLabel = null!, _outsideLabel = null!, _rainLabel = null!, _classLabel = null!;
    private double _sheetWait; // bis die Werte wieder gelesen werden; sie kommen zweimal je Sekunde

    /// <summary>Balkenfarben in der Reihenfolge von <see cref="CharacterSheet.Groups"/>: Obst, Gemüse, Getreide, Eiweiß, Milch.</summary>
    private static readonly Color[] FoodColors =
        [UiTheme.Dyed("b8432c"), UiTheme.Dyed("7f9d45"), UiTheme.Dyed("c89a3c"), UiTheme.Dyed("96603a"), UiTheme.Dyed("ddd0ab")];

    /// <summary>Wo der Spieler steht, für die Regenhäufigkeit; setzt die Spielsitzung.</summary>
    public Func<Vec3d>? Where { get; set; }

    /// <summary>Mit „×“ wurde das letzte offene Fenster geschlossen; die Spielsitzung fängt die Maus wieder ein.</summary>
    public Action? Dismissed { get; set; }

    /// <summary>Ist das große Fenster (Gepäck, Truhe, Station) offen?</summary>
    public bool MainOpen => IsOpen && _mainOpen;

    public bool CharacterOpen => IsOpen && _characterOpen;

    private void BuildCharacter(Control host)
    {
        _character = new FloatingWindow { Visible = false };
        host.AddChild(_character);
        _character.SetTitle("Charakter", null); // ohne Bild wie das Inventar
        _character.OfferHelp(() => OpenLexicon?.Invoke("guide:charakter"));
        _character.Closed = () =>
        {
            CloseCharacter();
            if (!IsOpen) Dismissed?.Invoke();
        };
        _character.Moved = share =>
        {
            (_characterShare, _characterWish) = ((share.X, share.Y), false);
            GameSettings.PlaceWindow(CharacterPlace, share);
        };
        _character.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true }) _character.MoveToFront(); };

        var columns = new HBoxContainer();
        columns.AddThemeConstantOverride("separation", 16);
        _character.Body.AddChild(columns);
        BuildWorn(columns);
        BuildSheet(columns);

        var footer = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        footer.AddThemeConstantOverride("separation", 18);
        _character.Body.AddChild(footer);
        Label Note()
        {
            var l = new Label();
            l.AddThemeFontSizeOverride("font_size", 14);
            l.AddThemeColorOverride("font_color", UiTheme.LightSoft);
            footer.AddChild(l);
            return l;
        }
        (_dateLabel, _outsideLabel, _rainLabel, _classLabel) = (Note(), Note(), Note(), Note());
    }

    /// <summary>Die Figur mit ihren Feldern: links Rüstung und Nebenhand, rechts die Kleidung, darunter der Schutz.</summary>
    private void BuildWorn(Control parent)
    {
        var gear = new HBoxContainer();
        gear.AddThemeConstantOverride("separation", 8);
        parent.AddChild(gear);

        VBoxContainer Column(string heading)
        {
            var column = new VBoxContainer();
            column.AddThemeConstantOverride("separation", 4);
            gear.AddChild(column);
            var title = Heading(heading);
            title.HorizontalAlignment = HorizontalAlignment.Center;
            title.AddThemeFontSizeOverride("font_size", 15);
            column.AddChild(title);
            return column;
        }
        SlotView Cell(Control column, string caption, SlotArea area, int index)
        {
            var cell = new VBoxContainer();
            cell.AddThemeConstantOverride("separation", 0);
            column.AddChild(cell);
            var view = MakeSlot(cell, area, index);
            var l = new Label { Text = caption, HorizontalAlignment = HorizontalAlignment.Center };
            l.AddThemeFontSizeOverride("font_size", 12);
            cell.AddChild(l);
            return view;
        }

        var cells = new SlotView[ArmorRules.Slots];
        var armor = Column("Rüstung");
        for (int i = 0; i < ArmorRules.ArmorSlots; i++) cells[i] = Cell(armor, ArmorRules.SlotName(i), SlotArea.Armor, i);
        // Amboss-Umbau, Teil B: Nebenhand (Zange …), Taste X tauscht sie mit dem gewählten Feld der Schnellleiste
        _offHand = Cell(armor, "Nebenhand", SlotArea.OffHand, 0);

        var middle = new VBoxContainer();
        middle.AddThemeConstantOverride("separation", 6);
        gear.AddChild(middle);
        // die eigene Figur mit dem, was sie trägt; mit gehaltener Maustaste drehbar
        _figure = new FigureView(GameSettings.Look) { CustomMinimumSize = new Vector2(150, 280), MouseFilter = Control.MouseFilterEnum.Stop };
        _figure.GuiInput += e =>
        {
            if (e is InputEventMouseMotion m && (m.ButtonMask & MouseButtonMask.Left) != 0) _figure.Turn(m.Relative.X * 0.012f);
        };
        middle.AddChild(_figure);
        // feste Höhe für alle fünf Zeilen, die vorkommen: das Fenster wächst nicht, wenn man sich anzieht
        _armorLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center, CustomMinimumSize = new Vector2(150, 118) };
        _armorLabel.AddThemeFontSizeOverride("font_size", 14);
        middle.AddChild(_armorLabel);

        // die Stirnlampe über Mütze und Kleidung, wie an der Figur
        var clothing = Column("Kleidung");
        const int lamp = Selfcraft.Core.World.Outfit.HeadlampSlot;
        foreach (int i in Enumerable.Range(ArmorRules.ClothingFirst, lamp - ArmorRules.ClothingFirst).Prepend(lamp))
            cells[i] = Cell(clothing, ArmorRules.SlotName(i), SlotArea.Armor, i);
        var extra = Column("Zubehör"); // Gesicht, Schulter, Mantel, Hände: von oben nach unten wie am Körper
        foreach (int i in new[] { Garments.FaceSlot, Garments.ShoulderSlot, Garments.CoatSlot, Garments.HandsSlot })
            cells[i] = Cell(extra, ArmorRules.SlotName(i), SlotArea.Armor, i);
        _armor.AddRange(cells); // die Liste zählt wie die Felder am Körper
    }

    /// <summary>Die Körperwerte: was der Server meldet und was die Rüstung nimmt, dazu die Ernährung.</summary>
    private void BuildSheet(Control parent)
    {
        var sheet = new VBoxContainer();
        sheet.AddThemeConstantOverride("separation", 4);
        parent.AddChild(sheet);

        GridContainer Section(string heading)
        {
            sheet.AddChild(Heading(heading));
            var grid = new GridContainer { Columns = 2 };
            grid.AddThemeConstantOverride("h_separation", 10);
            grid.AddThemeConstantOverride("v_separation", 3);
            sheet.AddChild(grid);
            return grid;
        }
        Label Name(string text)
        {
            var l = new Label { Text = text, CustomMinimumSize = new Vector2(140, 0) };
            l.AddThemeFontSizeOverride("font_size", 15);
            return l;
        }
        void Values(string heading, IEnumerable<SheetRow> rows)
        {
            var grid = Section(heading);
            foreach (var row in rows)
            {
                grid.AddChild(Name(row.Name));
                var value = new Label { Text = row.Value, HorizontalAlignment = HorizontalAlignment.Right, CustomMinimumSize = new Vector2(112, 0) };
                value.AddThemeFontSizeOverride("font_size", 15);
                grid.AddChild(value);
                _sheetValues.Add(value);
            }
        }
        Values("Körper", CharacterSheet.Body(null, default));
        Values("Fernkampf", CharacterSheet.Ranged(default));
        var food = Section("Ernährung");
        foreach (var group in CharacterSheet.Groups)
        {
            food.AddChild(Name(ItemRegistry.FoodGroupNames[(int)group]));
            var bar = new FillBar(112, 16) { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
            food.AddChild(bar);
            _foodBars.Add(bar);
        }
    }

    public void OpenCharacter()
    {
        if (!_root.Visible)
        {
            _root.Visible = true;
            MouseCapture.Release();
            _center.Visible = false;
            _listPanel.Visible = false;
        }
        if (!_characterOpen)
        {
            (_characterShare, _characterWish) = (GameSettings.WindowPlace(CharacterPlace) is { } share ? (share.X, share.Y) : null, true);
            (_characterOpen, _characterPlaced, _rearrange) = (true, false, true);
            _character.Visible = true;
            _character.MoveToFront();
        }
        Refresh();
    }

    /// <summary>Nur das Charakterfenster zu; ist sonst nichts offen, ist damit alles zu.</summary>
    public void CloseCharacter()
    {
        if (!CharacterOpen) return;
        if (!_mainOpen)
        {
            Close();
            return;
        }
        (_characterOpen, _rearrange) = (false, true);
        _character.Visible = false;
    }

    private void RefreshArmor()
    {
        if (!_characterOpen) return;
        for (int i = 0; i < _armor.Count; i++) Show(_armor[i], _client.Armor[i]);
        _figure.Wear([.. _client.Armor.Select(Selfcraft.Core.World.Outfit.WornId)], ArmorRules.Parts(_client.Armor, _client.Builds));
        _figure.Carry([.. Enumerable.Range(Inventory.FirstBag, Inventory.BagSlots).Select(i => _client.Inventory[i].Id)]);
        Show(_offHand, _client.OffHand);
        // der Schutz im Mittel, darunter Hieb, Stich und Wucht je eine Zeile, dann Wärme und Gewicht
        _armorLabel.Text = ArmorText.WornText(_client.Armor, _client.Builds);
        RefreshSheet();
    }

    private void RefreshSheet()
    {
        _sheetWait = 0.25;
        var stats = _client.Stats;
        var burden = _client.ClassBurden(ArmorRules.BurdenOf(_client.Armor, _client.Builds));
        var cls = _client.ClassStats;
        _classLabel.Visible = cls.Id != Selfcraft.Core.Content.Classes.ClassId.Commoner;
        _classLabel.Text = $"Klasse: {cls.Class.Name}";
        var comfort = (Vitals.ComfortMinFor(_client.Rules) - ArmorRules.Warmth(_client.Armor, _client.Builds), Vitals.ComfortMax + ArmorRules.Shade(_client.Armor));
        SheetRow[] rows = [.. CharacterSheet.Body(stats, burden, comfort, cls.Factor(Selfcraft.Core.Content.Classes.ClassStat.Walk)), .. CharacterSheet.Ranged(burden)];
        for (int i = 0; i < rows.Length; i++) _sheetValues[i].Text = rows[i].Value;
        for (int i = 0; i < _foodBars.Count; i++) _foodBars[i].Set(CharacterSheet.Nutrient(stats, CharacterSheet.Groups[i]), "", FoodColors[i]);

        double? rain = null;
        if (Where?.Invoke() is { } at && at.ToBlockPos() is var pos && _client.World.GetChunk(pos.Chunk)?.Climate is { Length: ColumnClimate.Size } climate)
            rain = ColumnClimate.At(climate, pos.X & WorldConstants.ChunkMask, pos.Z & WorldConstants.ChunkMask).Rain;
        var footer = CharacterSheet.Footer(_client.Calendar, stats, rain);
        Label[] labels = [_dateLabel, _outsideLabel, _rainLabel];
        for (int i = 0; i < labels.Length; i++)
        {
            labels[i].Visible = i < footer.Length;
            if (i < footer.Length) labels[i].Text = footer[i];
        }
    }

    // ---------------- Platz ----------------

    /// <summary>
    /// Passt neben Gepäck und Charakter noch die Gegenstandsliste? Gerechnet ohne die Rezeptanzeige, damit ein Klick in die Liste sie nicht selbst
    /// verschwinden lässt; ein wenig kleiner dürfen die Fenster dafür werden. Hat der Spieler das Charakterfenster hingeschoben, muss das große links oder
    /// rechts davon Platz haben.
    /// </summary>
    private bool FitsBesideList()
    {
        float main = _frame.GetCombinedMinimumSize().X - (_recipeColumn.Visible && !_terminalLayout ? _recipeColumn.GetCombinedMinimumSize().X + 10 : 0);
        var own = _character.GetCombinedMinimumSize();
        float room = _root.Size.X - ListWidth - ListGap;
        if (_characterShare is not { } share) return (main + own.X + SideGap) * 0.85f + 2 * SideGap <= room;
        var spot = WindowSpots.AtShare(_root.Size.X, _root.Size.Y, own.X, own.Y, share);
        return MathF.Max(spot.X - 2 * SideGap, room - spot.Right - 2 * SideGap) >= main * 0.85f;
    }

    /// <summary>Oben so, dass es in der Mitte steht und darunter Leben und Sättigung frei bleiben, soweit Platz ist.</summary>
    private float TopFor(float high)
    {
        float top = MathF.Max(SideGap, (_root.Size.Y - high) / 2);
        return top - Math.Clamp(top + high + SideGap - (_root.Size.Y - VitalsRoom), 0, top - SideGap);
    }

    /// <summary>
    /// Ohne Nebenfenster, also höchstens Gepäck und Charakter: das Charakterfenster allein in der Mitte, neben dem großen links davon, beide gleich stark
    /// verkleinert, wenn sie sonst nicht passen, und nie auf der Gegenstandsliste. Hat der Spieler eines verschoben, bleibt es dort und das andere weicht zur
    /// Seite; hat er beide verschoben, stehen sie, wie er will.
    /// </summary>
    private void ArrangeCharacter(Vector2 view, Vector2 need, Vector2 own)
    {
        float room = view.X - ListRoom;
        float wide = own.X + (_mainOpen ? need.X + SideGap : 0), high = MathF.Max(own.Y, _mainOpen ? need.Y : 0);
        float scale = MathF.Min(1, MathF.Min((room - 2 * SideGap) / wide, (view.Y - 2 * SideGap) / high));
        _shrink = _mainOpen ? scale : 1;
        _character.Show(own, scale);
        var mine = own * scale;
        var main = need * scale;
        float left = MathF.Max(SideGap, MathF.Round((room - mine.X - (_mainOpen ? main.X + SideGap : 0)) / 2));
        float top = TopFor(mine.Y);
        if (_mainOpen) top = MathF.Min(top, TopFor(main.Y)); // oben bündig
        var at = new Vector2(left, MathF.Round(top));
        var mainAt = new Vector2(at.X + mine.X + SideGap, at.Y);
        if (_characterShare is { } share)
        {
            var spot = WindowSpots.AtShare(view.X, view.Y, mine.X, mine.Y, share);
            at = new Vector2(spot.X, spot.Y);
            if (_mainOpen && _mainShare is null) // in der Mitte, sonst neben das Charakterfenster
                mainAt.X = Beside(MathF.Round((room - main.X) / 2), main.X, at.X, mine.X, room);
        }
        else if (_mainOpen && _mainShare is { } mainShare)
        {
            var free = (view - 2 * SideGap * Vector2.One - main).Max(Vector2.Zero);
            var spot = SideGap * Vector2.One + free * mainShare;
            float x = MathF.Min(spot.X, room - SideGap - main.X);
            at = new Vector2(Beside(x - SideGap - mine.X, mine.X, x, main.X, room), MathF.Round(Math.Clamp(spot.Y, SideGap, MathF.Max(SideGap, view.Y - SideGap - mine.Y))));
        }
        _character.Position = at;
        _mainSpot = mainAt;
        _characterPlaced = true;
    }

    /// <summary>
    /// Waagrecht: so nah an <paramref name="wish"/> wie möglich, ohne das andere Fenster (ab <paramref name="other"/>, <paramref name="width"/> breit) zu
    /// verdecken. Passt es weder links noch rechts davon, auf die Seite mit mehr Platz und ein Stück darüber.
    /// </summary>
    private static float Beside(float wish, float own, float other, float width, float room)
    {
        float last = MathF.Max(SideGap, room - SideGap - own);
        float near = Math.Clamp(wish, SideGap, last);
        if (near + own + SideGap <= other || near >= other + width + SideGap) return near;
        float before = other - SideGap - own, after = other + width + SideGap;
        bool fitsBefore = before >= SideGap, fitsAfter = after <= last;
        if (fitsBefore && (!fitsAfter || MathF.Abs(before - wish) <= MathF.Abs(after - wish))) return before;
        if (fitsAfter) return after;
        return other - SideGap > room - SideGap - other - width ? SideGap : last;
    }

    // ---------------- Für den Probelauf ----------------

    /// <summary>Die Figur im Charakterfenster, null wenn gerade keine zu sehen ist.</summary>
    public FigureView? Figure => _figure.IsVisibleInTree() ? _figure : null;

    /// <summary>Wo das Charakterfenster steht; leer, wenn es zu ist.</summary>
    public Rect2 CharacterRectForProbe => CharacterOpen ? _character.GetGlobalRect() : new Rect2();

    /// <summary>Was in den Körperwerten steht, je Zeile „Name Wert“, dazu die Fußzeile.</summary>
    public string SheetTextForProbe => string.Join("; ", CharacterSheet.Body(null, default).Concat(CharacterSheet.Ranged(default)).Select((r, i) => $"{r.Name} {_sheetValues[i].Text}"))
        + " | " + string.Join(" · ", new[] { _dateLabel, _outsideLabel, _rainLabel }.Where(l => l.Visible).Select(l => l.Text))
        + " | " + string.Join(" ", _foodBars.Select((_, i) => $"{CharacterSheet.Nutrient(_client.Stats, CharacterSheet.Groups[i]):0.00}"));

    /// <summary>Die Mitte eines Rüstungs- oder Kleidungsfelds, mit −1 die der Nebenhand.</summary>
    public Vector2 ArmorSlotForProbe(int slot) => (slot < 0 ? _offHand : _armor[slot]).Panel.GetGlobalRect().GetCenter();

    /// <summary>Die Mitte des Knopfs „?“.</summary>
    public Vector2 CharacterHelpForProbe => _character.HelpButton!.GetGlobalRect().GetCenter();

    /// <summary>Das Charakterfenster verschieben wie mit der Maus.</summary>
    public void MoveCharacterForProbe(Vector2 to)
    {
        _character.Position = to;
        _character.KeepInView();
        (_characterShare, _characterWish) = ((_character.Share.X, _character.Share.Y), false);
    }
}
