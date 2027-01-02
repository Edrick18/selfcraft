using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Player;

// Regal und Schrank aus Teilen frei einräumen: worauf der Blick im Regal zeigt, der Umriss davor, drehen. Die Regeln stehen in ShelfRules, entschieden wird am Server
public partial class PlayerController
{
    /// <summary>Was der Blick in einem Regal trifft und was ein Klick dort täte.</summary>
    /// <param name="Slot">Feld des Stücks im Blick, −1 ohne.</param>
    /// <param name="Plan">Mit etwas in der Hand: wohin es käme; null, wenn es nicht hineinpasst oder die Hand leer ist.</param>
    public sealed record ShelfView(BlockPos At, ushort Block, ShelfFrame Frame, IReadOnlyList<ShelfPiece> Pieces, int Slot, ShelfSpot Spot, ItemStack Held, ShelfPlan? Plan);

    /// <summary>So weit (Pixel) darf die leere Hand an einem dünnen Stück vorbeizielen.</summary>
    private const float SlimMiss = 0.6f;

    /// <summary>So hoch (Pixel) schwebt der Umriss über dem Brett, sonst verschwänden seine unteren Linien in der Maserung.</summary>
    private const float Lifted = 0.15f;

    private MeshInstance3D _shelfGhost = null!, _shelfArrow = null!;
    private (int Width, int Color) _ghostLook = (-1, -1);
    private ulong _shelfSeenAt = ulong.MaxValue;
    private ShelfView? _shelfSeen;
    private (BlockPos At, ushort Block, ShelfFrame Frame, ItemStack[]? Items, int[]? Spots, int Slot, ShelfSpot Spot, ItemStack Held, bool Many) _planFor;
    private ShelfPlan? _plan;
    private (ushort Item, int Turn) _shelfTurn;

    /// <summary>Was gerade im Regal gemeint ist; null, wenn der Blick auf keines zeigt oder seine Türen zu sind. Je Bild einmal ausgerechnet.</summary>
    public ShelfView? ShelfAim
    {
        get
        {
            ulong now = Engine.GetProcessFrames();
            if (_shelfSeenAt == now) return _shelfSeen;
            _shelfSeenAt = now;
            return _shelfSeen = SeeShelf();
        }
    }

    /// <summary>Die Drehung, mit der das Ding in der Hand ins Regal kommt; nach vorn, sobald es ein anderes ist.</summary>
    private int ShelfTurn => _shelfTurn.Item == _client.Inventory.SelectedStack.Id ? _shelfTurn.Turn : 0;

    private ShelfView? SeeShelf()
    {
        if (Target is not { } hit || TargetCreature is not null) return null;
        ushort id = _client.World.GetBlock(hit.Block);
        bool cabinet = Cabinets.Is(id);
        if (!cabinet && !Shelves.IsShelf(id) || cabinet && Cabinets.IsShut(id)) return null;
        var p = hit.Block;
        var frame = Models.ShelfFrame(id, cabinet ? 0 : Shelves.Mask(id, (x, y, z) => _client.World.GetBlock(p.X + x, p.Y + y, p.Z + z)));
        var items = _client.Displays.TryGetValue(p, out var shown) ? shown : null;
        var spots = _client.ShelfSpots.TryGetValue(p, out var told) ? told : null;
        ShelfSize Size(ItemStack s) => Models.ShelfSizeOf(s, cabinet, _client.Guns);
        var pieces = items is null ? [] : ShelfRules.Pieces(items, spots, Size);
        var held = _client.Inventory.SelectedStack;
        int facing = cabinet ? Cabinets.FacingOf(id) : Modern.FacingOf(id);
        var (slot, spot) = ShelfRules.Look(frame, pieces, p, facing, AimEye, AimLook, ShelfTurn);
        if (slot < 0 && held.IsEmpty) (slot, spot) = ShelfRules.Look(frame, pieces, p, facing, AimEye, AimLook, near: SlimMiss);
        if (held.IsEmpty || !Shelves.Fits(ContainerKind.Shelf, held.Id) || Bags.IsFilled(held) || cabinet && HandIds.IsCabinetDoor(held.Id)) return new(p, id, frame, pieces, slot, spot, held, null);
        // mit Umschalt baut man einen Block daneben (SneakUse)
        bool many = KeyMap.Held(GameAction.Sneak);
        if (many && BlockRegistry.Exists(held.Id)) return new(p, id, frame, pieces, slot, spot, held, null);
        var asked = (p, id, frame, items, spots, slot, spot, held, many);
        if (_planFor != asked)
        {
            _planFor = asked;
            _plan = ShelfRules.Put(frame, items ?? new ItemStack[Shelves.ShelfMost], pieces, held, slot, spot, many, cabinet, Size);
        }
        return new(p, id, frame, pieces, slot, spot, held, _plan);
    }

    /// <summary>Was der Rechtsklick dem Server über die Stelle im Regal sagt (<see cref="ShelfClick"/>), 0 bei allem anderen.</summary>
    private int ShelfFine(in RayHit hit) => ShelfAim is not { } aim || aim.At != hit.Block ? 0
        : new ShelfClick(aim.Held.IsEmpty && SpotOf(aim) is { } own ? own : aim.Spot, aim.Slot, ShelfDeed.Use).Pack();

    private static ShelfSpot? SpotOf(ShelfView aim)
    {
        foreach (var p in aim.Pieces) if (p.Slot == aim.Slot) return p.Spot;
        return null;
    }

    /// <summary>Die Taste für Werkzeugmodus dreht im Regal: das Ding in der Hand, ehe es steht, mit leerer Hand das Stück im Blick; mit Umschalt andersherum.</summary>
    private bool TurnInShelf()
    {
        if (ShelfAim is not { } aim) return false;
        bool back = KeyMap.Held(GameAction.Sneak);
        if (aim.Held.IsEmpty)
        {
            if (SpotOf(aim) is not { } spot) return false;
            _client.UseBlock(aim.At, fine: new ShelfClick(spot, aim.Slot, back ? ShelfDeed.TurnBack : ShelfDeed.Turn).Pack());
            return true;
        }
        if (aim.Plan is null) return false;
        _shelfTurn = (aim.Held.Id, ShelfTurn + (back ? -1 : 1) & ShelfSpot.Turns - 1);
        _shelfSeenAt = ulong.MaxValue;
        return true;
    }

    // ---------------- Umriss ----------------

    /// <summary>Im Regal zeigt der Rahmen das Stück: wohin das Ding in der Hand käme, oder was die leere Hand nähme. Ein kleiner Pfeil sagt, wo vorn ist.</summary>
    private void ShowShelfAim()
    {
        if (_shelfGhost is null)
        {
            AddChild(_shelfGhost = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            AddChild(_shelfArrow = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
        _shelfGhost.Visible = _shelfArrow.Visible = false;
        if (!_selection.Visible || ShelfAim is not { } aim) return;
        (ShelfSpot Spot, ShelfSize Size) box;
        if (aim.Plan is { } plan) box = (plan.Spot, plan.Size);
        else if (aim.Held.IsEmpty && SpotOf(aim) is { } own) box = (own, FindSize(aim));
        else return;
        int width = GameSettings.Options.Int(GameOptions.OutlineWidth), color = GameSettings.Options.Int(GameOptions.OutlineColor);
        if (_ghostLook != (width, color))
        {
            _ghostLook = (width, color);
            var tint = color == 0 ? new Color(1, 1, 1, 0.6f) : FrameColor(color) with { A = 0.6f }; // im dunklen Regal wäre Schwarz kaum zu sehen
            _shelfGhost.Mesh = TargetFrame.BuildGhost(tint, Math.Max(2, width), arrow: false); // ein Bildpunkt risse auf schrägen Kanten ab
            _shelfArrow.Mesh = TargetFrame.BuildGhost(tint, Math.Max(2, width), arrow: true);
        }
        var (s, c) = ShelfSize.Turned(box.Spot.Turn);
        var (right, front) = (new Vector3(c, 0, -s), new Vector3(s, 0, c));
        var at = new Vector3(box.Spot.Px / 16 - 0.5f, 0, box.Spot.Pz / 16 - 0.5f);
        for (int k = 0; k < (Cabinets.Is(aim.Block) ? Cabinets.FacingOf(aim.Block) : Modern.FacingOf(aim.Block)); k++)
            (right, front, at) = (Out(right), Out(front), Out(at));
        static Vector3 Out(Vector3 v) => new(-v.Z, v.Y, v.X);
        var basis = new Basis(right * (box.Size.Wide / 16), Vector3.Up * (box.Size.High / 16), front * (box.Size.Deep / 16));
        var foot = _renderer.ToLocal(aim.At) + new Vector3(0.5f, (aim.Frame.Top(box.Spot.Board) + Lifted) / 16, 0.5f) + at;
        _shelfGhost.Transform = new Transform3D(basis, foot);
        _shelfArrow.Transform = new Transform3D(new Basis(right / 16, Vector3.Up / 16, front / 16), foot + front * ((box.Size.Deep / 2 + 0.25f) / 16));
        _shelfGhost.Visible = _shelfArrow.Visible = true;
        _selection.Visible = false; // ein Rahmen genügt
    }

    private static ShelfSize FindSize(ShelfView aim)
    {
        foreach (var p in aim.Pieces) if (p.Slot == aim.Slot) return p.Size;
        return default;
    }

    /// <summary>Für den Probelauf: wie lange (ms) ein Blick samt Platzsuche im Mittel rechnet, wenn sich jedes Mal etwas geändert hat.</summary>
    public double TimeShelfPlan(int times)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < times; i++)
        {
            _planFor = default;
            SeeShelf();
        }
        return clock.Elapsed.TotalMilliseconds / times;
    }

    /// <summary>Für den Probelauf: Ist ein Umriss im Regal zu sehen?</summary>
    public bool ShelfGhostShown => _shelfGhost is { Visible: true };
}
