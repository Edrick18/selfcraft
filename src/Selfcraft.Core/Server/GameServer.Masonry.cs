using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Bauen und Einrichten, Gruppe „Baustoffe und Farben“ (<see cref="Masonry"/>): Putz und Fachwerk streichen, das Muster am Fachwerk wechseln. Aufgerufen wird alles aus
/// GameServer.Modern.cs.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Rechtsklick auf einen Block; <c>true</c>, wenn hier etwas geschah. Kommt für jeden Block dran, also zuerst prüfen, ob er oder das Ding in der Hand gemeint ist.</summary>
    private bool UseMasonry(PlayerSession s, BlockPos pos, ushort id, bool sneak)
    {
        ushort held = s.Inventory.SelectedStack.Id;
        if (sneak || !Masonry.Reacts(id, held)) return false;
        if (DyeItems.IsPaint(held))
        {
            var dye = DyeItems.DyeIn(held);
            SwapMasonry(pos, id, Masonry.Painted(id, dye)!.Value);
            EmitSound(Sound.Salve, pos.Center);
            // ein Schälchen reicht für mehrere Blöcke: Leer ist es erst mit dem letzten, so streicht auch ein einzelnes alle
            if (++s.PaintStrokes >= Masonry.BlocksPerPaint)
            {
                s.PaintStrokes = 0;
                s.Inventory.TakeOne(s.Inventory.Selected);
                SendInventory(s);
            }
        }
        else
        {
            SwapMasonry(pos, id, Masonry.NextPattern(id));
            EmitSound(Sound.StepWood, pos.Center, Sounds.PlaceGain, Sounds.PlacePitch);
        }
        return true;
    }

    /// <summary>Den Block gegen seine andere Farbe oder sein anderes Muster tauschen; was herausgemeißelt ist, bleibt es.</summary>
    private void SwapMasonry(BlockPos pos, ushort old, ushort next)
    {
        var bits = Masonry.IsCut(old) ? _world.ShapeAt(pos) : null;
        _world.SetByPlayer(pos, next);
        BroadcastBlock(pos, next);
        if (bits is null) return;
        _world.SetShapeByPlayer(pos, bits);
        BroadcastShape(pos, bits);
    }

    /// <summary>
    /// Setzen: <c>true</c>, wenn die Gruppe selbst entscheidet (dann gilt <paramref name="id"/>, null mit <paramref name="refusal"/>). Fachwerk übernimmt das Muster des
    /// Fachwerks, an das man es setzt.
    /// </summary>
    private bool PlaceMasonry(PlayerSession s, BlockPos pos, ushort item, int look, byte face, ref ushort? id, ref string refusal)
    {
        if (!Masonry.IsTimber(item)) return false;
        if (face < 6 && PowerNet.Step(pos, face ^ 1) is var against && Masonry.IsTimber(_world.GetBlock(against))) id = Masonry.WithPattern(item, Masonry.PatternOf(_world.GetBlock(against)));
        return true;
    }

    /// <summary>Der Block steht; weitere Teile dazusetzen.</summary>
    private void MasonryPlaced(PlayerSession s, BlockPos pos, ushort id) { }

    /// <summary>Der Block ist weg; was dazugehörte, mitnehmen.</summary>
    private void MasonryRemoved(BlockPos pos, ushort removed) { }

    /// <summary>In jedem Takt.</summary>
    private void TickMasonry() { }
}
