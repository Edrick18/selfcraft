using System;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

// Die Spielseite der Bauwerkzeuge (Core: Content/Modes/BuildTools): was Maus und Tasten mit dem Fluchtstab in der Hand tun.

namespace Selfcraft.Game.Player;

/// <summary>Was der Fluchtstab gerade tut; umgestellt wird er im Fenster (<see cref="Ui.BuildWindow"/>).</summary>
public enum PoleMode
{
    Select,
    Paste,
    Ball,
    Cylinder,
    Brush,
}

/// <summary>Die Einstellungen des Fluchtstabs, gemeinsam für Hand, Fenster und Vorschau.</summary>
public sealed class PoleSettings
{
    public PoleMode Mode { get; set; } = PoleMode.Select;
    public ushort Block { get; set; } = BlockIds.Stone;
    public ushort Other { get; set; } = BlockIds.Dirt;
    public BuildMask Mask { get; set; } = BuildMask.All;

    public int Radius { get; set; } = 5;
    public int Height { get; set; } = 6;
    public bool Hollow { get; set; }

    public BrushKind Brush { get; set; } = BrushKind.Raise;
    public int BrushRadius { get; set; } = 5;
    public int Strength { get; set; } = 2;

    /// <summary>Beim Einfügen auch Luft: Was dort steht, verschwindet.</summary>
    public bool Air { get; set; } = true;

    /// <summary>So viel höher oder tiefer als angeschaut wird eingefügt.</summary>
    public int Lift { get; set; }

    /// <summary>Richtung zum Verschieben und Wiederholen (<see cref="BuildRules.Dir"/>).</summary>
    public int Way { get; set; }
    public int Count { get; set; } = 1;
}

public sealed partial class PlayerController
{
    /// <summary>So weit (Blöcke) reicht der Blick durch den Fluchtstab.</summary>
    public const int PoleReach = 200;

    /// <summary>Gehalten malt der Pinsel so oft weiter (Sekunden).</summary>
    private const double BrushRepeat = 0.35;

    private double _brushWait;

    public PoleSettings Pole { get; } = new();

    public bool HoldsPole => _client.Inventory.SelectedStack is { IsEmpty: false, Id: PoleItems.Pole };

    /// <summary>Worauf der Fluchtstab zeigt, auch weit weg; null, wenn man ihn nicht hält oder in den Himmel sieht.</summary>
    public RayHit? PoleHit { get; private set; }

    /// <summary>Die Seite der Auswahl, die das Mausrad verschöbe, −1 = keine (<see cref="BuildRules.Dir"/>).</summary>
    public int PoleSide { get; private set; } = -1;

    /// <summary>Strg: andere Wirkung (Feld davor statt des Blocks, Mausrad verschiebt).</summary>
    public bool PoleOther => HoldsPole && KeyMap.Held(GameAction.Sprint);

    public event Action? BuildWindowRequested;

    /// <summary>Wohin eingefügt würde: die untere Nordwestecke.</summary>
    public BlockPos? PastePlace(int sizeX, int sizeZ) => PoleCell is { } c ? c.Offset(-(sizeX / 2), Pole.Lift, -(sizeZ / 2)) : null;

    /// <summary>Das freie Feld vor der angeschauten Seite.</summary>
    public BlockPos? PoleCell => PoleHit is { } h ? h.Block.Offset(h.NormalX, h.NormalY, h.NormalZ) : null;

    /// <summary>Wo die Mitte einer Kugel oder eines Zylinders (unten) läge.</summary>
    public BlockPos? RoundPlace => PoleHit is { } h ? h.Block.Offset(0, Pole.Lift, 0) : null;

    /// <summary>In jedem Bild: worauf er zeigt.</summary>
    private void AimPole(double delta)
    {
        bool on = HoldsPole && !Bare && !_client.IsDead;
        PoleHit = on && VoxelRaycast.Cast(_client.World, AimEye, AimLook, PoleReach, VoxelRaycast.IsSelectable, fit: true) is { Distance: > 0 } hit ? hit : null;
        PoleSide = on && Pole.Mode == PoleMode.Select && PoleOther && _client.Build.Box is { } box ? SideSeen(box, AimEye, AimLook) : -1;
        _brushWait -= delta;
        if (on && Pole.Mode == PoleMode.Brush && ControlsActive && KeyMap.Held(GameAction.Use) && _brushWait <= 0 && _client.Build.Progress < 0) UsePole();
    }

    /// <summary>Durch welche Seite der Blick in den Kasten tritt; wer darin steht, sieht die Seite, durch die er hinausgeht.</summary>
    public static int SideSeen(BuildBox box, Vec3d eye, Vec3d look)
    {
        double enter = double.NegativeInfinity, leave = double.PositiveInfinity;
        int into = -1, out_ = -1;
        for (int axis = 0; axis < 3; axis++)
        {
            var (low, high) = axis switch { 0 => (box.Min.X, box.Max.X + 1), 1 => (box.Min.Y, box.Max.Y + 1), _ => (box.Min.Z, box.Max.Z + 1) };
            var (at, dir) = axis switch { 0 => (eye.X, look.X), 1 => (eye.Y, look.Y), _ => (eye.Z, look.Z) };
            var (up, down) = axis switch { 0 => (0, 1), 1 => (2, 3), _ => (4, 5) };
            if (Math.Abs(dir) < 1e-9)
            {
                if (at < low || at > high) return -1;
                continue;
            }
            double a = (low - at) / dir, b = (high - at) / dir;
            var (near, far, nearSide, farSide) = a < b ? (a, b, down, up) : (b, a, up, down);
            if (near > enter) (enter, into) = (near, nearSide);
            if (far < leave) (leave, out_) = (far, farSide);
        }
        return enter > leave || leave < 0 ? -1 : enter > 0 ? into : out_;
    }

    /// <summary>Die Tasten, die mit dem Fluchtstab in der Hand etwas anderes bedeuten. Wahr: erledigt.</summary>
    private bool PoleKey(InputEvent e)
    {
        if (!HoldsPole || _client.Spectator) return false;
        if (KeyMap.Pressed(GameAction.ToolMode, e)) BuildWindowRequested?.Invoke();
        else if (KeyMap.Pressed(GameAction.Attack, e))
        {
            SwingHand();
            _aloneHeld = true;
            StrikePole();
        }
        else if (KeyMap.Pressed(GameAction.PickBlock, e) && PoleHit is { } hit)
        {
            ushort block = BuildRules.ItemOf(_client.World.GetBlock(hit.Block));
            if (!BuildRules.Fills(block)) return true;
            if (PoleOther) Pole.Other = block;
            else Pole.Block = block;
        }
        else if (PoleOther && KeyMap.Pressed(GameAction.PrevSlot, e)) TurnPole(1);
        else if (PoleOther && KeyMap.Pressed(GameAction.NextSlot, e)) TurnPole(-1);
        else return false;
        return true;
    }

    private void Ask(BuildAct act, BlockPos at = default, int a = 0, int b = 0, ushort block = 0) => _client.SendContent(new BuildMsg(act, at, a, b, block));

    /// <summary>Linke Taste: die erste Ecke, eine Vierteldrehung oder der Pinsel andersherum.</summary>
    private void StrikePole()
    {
        switch (Pole.Mode)
        {
            case PoleMode.Select when PoleHit is { } hit:
                Ask(BuildAct.First, PoleOther ? PoleCell!.Value : hit.Block);
                break;
            case PoleMode.Paste:
                Ask(BuildAct.Turn, a: 1);
                break;
            case PoleMode.Brush when PoleHit is { } hit && Pole.Brush is BrushKind.Raise or BrushKind.Lower:
                Paint(hit.Block, Pole.Brush == BrushKind.Raise ? BrushKind.Lower : BrushKind.Raise);
                break;
        }
    }

    /// <summary>Rechte Taste: die zweite Ecke, einfügen, bauen, malen.</summary>
    private void UsePole()
    {
        if (PoleHit is not { } hit) return;
        switch (Pole.Mode)
        {
            case PoleMode.Select:
                Ask(BuildAct.Second, PoleOther ? PoleCell!.Value : hit.Block);
                break;
            case PoleMode.Paste:
                if (_client.Clip is not { } clip) return;
                Ask(BuildAct.Paste, PastePlace(clip.SizeX, clip.SizeZ)!.Value, Pole.Air ? 1 : 0);
                break;
            case PoleMode.Ball:
                Ask(BuildAct.Ball, RoundPlace!.Value, Pole.Radius, Pole.Hollow ? 1 : 0, Pole.Block);
                break;
            case PoleMode.Cylinder:
                Ask(BuildAct.Cylinder, RoundPlace!.Value, Pole.Radius, Pole.Hollow ? -Pole.Height : Pole.Height, Pole.Block);
                break;
            case PoleMode.Brush:
                Paint(hit.Block, Pole.Brush);
                break;
        }
    }

    private void Paint(BlockPos at, BrushKind kind)
    {
        _brushWait = BrushRepeat;
        Ask(BuildAct.Brush, at, Pole.BrushRadius | (int)kind << 8, Pole.Strength, Pole.Block);
    }

    /// <summary>Mausrad mit Strg: Seite der Auswahl, Höhe beim Einfügen, sonst die Größe.</summary>
    private void TurnPole(int by)
    {
        switch (Pole.Mode)
        {
            case PoleMode.Select:
                if (PoleSide >= 0) Ask(BuildAct.Shift, a: PoleSide, b: by);
                break;
            case PoleMode.Paste:
                Pole.Lift = Math.Clamp(Pole.Lift + by, -BuildRules.MaxSide, BuildRules.MaxSide);
                break;
            case PoleMode.Brush:
                Pole.BrushRadius = Math.Clamp(Pole.BrushRadius + by, 0, BuildRules.MaxBrush);
                break;
            default:
                Pole.Radius = Math.Clamp(Pole.Radius + by, 0, BuildRules.MaxRadius);
                break;
        }
    }

    partial void ModesClick(ItemStack held, int? creature, RayHit? hit, ref bool done)
    {
        if (!HoldsPole) return;
        SwingHand();
        UsePole();
        _placeTimer = 1e9; // einmal je Druck
        done = true;
    }

    /// <summary>Was die Tasten mit dem Fluchtstab gerade tun, für die Tastenhilfe; falsch, wenn man ihn nicht hält.</summary>
    public bool PoleHints(Action<GameAction, string> say)
    {
        if (!HoldsPole) return false;
        bool aims = PoleHit is not null;
        switch (Pole.Mode)
        {
            case PoleMode.Select:
                if (aims) say(GameAction.Attack, "erste Ecke");
                if (aims) say(GameAction.Use, "zweite Ecke");
                if (PoleSide >= 0) say(GameAction.PrevSlot, "Seite verschieben");
                break;
            case PoleMode.Paste:
                say(GameAction.Attack, "drehen");
                if (aims && _client.Clip is not null) say(GameAction.Use, "einfügen");
                break;
            case PoleMode.Brush:
                if (aims) say(GameAction.Use, NameOf(Pole.Brush));
                if (aims && Pole.Brush is BrushKind.Raise or BrushKind.Lower) say(GameAction.Attack, NameOf(Pole.Brush == BrushKind.Raise ? BrushKind.Lower : BrushKind.Raise));
                break;
            default:
                if (aims) say(GameAction.Use, Pole.Mode == PoleMode.Ball ? "Kugel bauen" : "Zylinder bauen");
                break;
        }
        say(GameAction.ToolMode, "Bauen");
        return true;
    }

    private static string NameOf(BrushKind kind) => kind switch { BrushKind.Raise => "anheben", BrushKind.Lower => "absenken", BrushKind.Smooth => "glätten", _ => "bedecken" };
}
