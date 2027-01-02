using System;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Ui;

/// <summary>Wahl nach Bildern: welches Gefäß auf der Töpferscheibe entsteht und welches Stück an der Glasmacherpfeife.</summary>
public partial class KilnWindow(GameClient client) : StudioWindow
{
    private PictureGrid _grid = null!;
    private BlockPos? _wheel;
    private ushort _held;

    /// <summary>Gewählt: auf dieser Scheibe (null: an der Pfeife) die Form mit dieser Nummer.</summary>
    public event Action<BlockPos?, int>? Chosen;

    protected override void Build()
    {
        Box.CustomMinimumSize = new Vector2(440, 0);
        Box.AddChild(_grid = new PictureGrid());
        var row = Row(Box, BoxContainer.AlignmentMode.Center);
        var close = new Button { Text = "Schließen", CustomMinimumSize = new Vector2(200, 36) };
        close.Pressed += RequestClose;
        row.AddChild(close);
    }

    public void OpenWheel(BlockPos wheel)
    {
        var held = client.Inventory.SelectedStack;
        var kind = Workpieces.KindFor(held.Id);
        ushort clay = Workpieces.Material(kind);
        (_wheel, _held) = (wheel, held.Id);
        Heading.Text = "Töpferscheibe";
        var (speed, _) = PotteryWheel.Pace(KilnIds.Of(client.World.GetBlock(wheel)).Kind.Part);
        var fits = PotteryWheel.Forms.Select((f, i) => (Form: f, Number: i)).Where(x => PotteryWheel.Takes(x.Form, kind)).ToArray();
        _grid.Begin(fits.Length, Frame);
        int have = client.Inventory.CountOf(clay);
        foreach (var (f, i) in fits)
        {
            int need = PotteryWheel.Clay(f);
            _grid.Add(ItemRegistry.Get(f.Raw).Name, $"{need} {ItemRegistry.Get(clay).Name}, etwa {PotteryWheel.Seconds(i) / speed:0} s", f.Raw, i, () => Choose(i), have >= need || client.Creative);
        }
        Appear();
    }

    public void OpenPipe()
    {
        (_wheel, _held) = (null, KilnIds.Pipe);
        Heading.Text = "Glasmacherpfeife";
        _grid.Begin(Glassworks.Forms.Length, Frame);
        foreach (var form in Glassworks.Forms)
        {
            int gathers = Glassworks.Gathers(form);
            _grid.Add(Glassworks.FormName(form), gathers == 1 ? $"1 Posten Glas, {Glassworks.Way(form).Count} Handgriffe" : $"{gathers} Posten Glas, {Glassworks.Way(form).Count} Handgriffe",
                KilnIds.Piece(form, 0).Id, (int)form, () => Choose((int)form));
        }
        Appear();
    }

    /// <summary>Auch für den Probelauf.</summary>
    public void Choose(int form)
    {
        Chosen?.Invoke(_wheel, form);
        RequestClose();
    }

    protected override bool StillThere() => client.Inventory.SelectedStack.Id == _held
        && (_wheel is not { } at || KilnIds.IsWheel(client.World.GetBlock(at)) && PotteryWheel.View(client.Displays.TryGetValue(at, out var shown) ? shown : null) is null);

    protected override void Step() { }
}
