using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Mosaike am Server (<see cref="Mosaics"/>): legen und umlegen. Abgekratzt werden sie wie jede Auflage (GameServer.Walls.cs).</summary>
public sealed partial class GameServer
{
    /// <summary>
    /// Aus <see cref="HearthPack.Receive"/>: Das Bild kommt auf diese Seite, am Boden zum Spieler hin. Liegt dort schon ein Mosaik, zahlt man nur, was dazukommt, und bekommt zurück, was
    /// übrig ist.
    /// </summary>
    internal void LayMosaic(int player, MosaicPutMsg m)
    {
        if (PlayerById(player) is not { Dead: false } s || !HearthIds.IsStone(s.Inventory.SelectedStack.Id) || !InReach(s, m.Pos)) return;
        var before = Mosaics.PictureAt(_world.OverlaysAt(m.Pos), m.Face);
        if (before is null ? OverlayRefusal(s, m.Pos, m.Face, Mosaics.Look) is { } why : (why = MayTouch(s, m.Pos, ClaimRight.All, locks: true) && !TradeForbids(s, m.Pos) ? null : "Das gehört jemand anderem.") is not null)
        {
            Reply(s, why!);
            return;
        }
        ushort entry = Mosaics.Entry(Overlays.TurnFor(m.Face, Doors.FacingFromYaw(s.Yaw)));
        var need = Mosaics.Bill(m.Picture);
        var had = before is null ? [] : Mosaics.Bill(before);
        if (!Creative(s))
        {
            foreach (var (color, count) in need)
                if (count - had.GetValueOrDefault(color) is > 0 and var more && s.Inventory.CountOf(HearthIds.StoneItem(color)) is var have && have < more)
                {
                    Reply(s, $"Es fehlen {more - have} × {ItemRegistry.Get(HearthIds.StoneItem(color)).Name}.");
                    return;
                }
            foreach (var (color, count) in need)
                for (int i = count - had.GetValueOrDefault(color); i > 0; i--) s.Inventory.TakeOneOf(HearthIds.StoneItem(color), out _);
            foreach (var (color, count) in had)
                if (count - need.GetValueOrDefault(color) is > 0 and var spare) GiveOrDrop(s, new ItemStack(HearthIds.StoneItem(color), spare), m.Pos.Center, send: false);
            SendInventory(s);
        }
        SetOverlay(m.Pos, m.Face, entry, m.Picture);
        EmitSound(Sound.PlaceStone, m.Pos.Center, 0.6f, 1.7f);
    }

    /// <summary>Für Tests und den Probelauf: ein Mosaik ohne Prüfung.</summary>
    public void SetMosaicForTest(BlockPos pos, int face, byte[] picture, int turn = 0) => RunOnTick(() => SetOverlay(pos, face, Mosaics.Entry(turn), picture));
}
