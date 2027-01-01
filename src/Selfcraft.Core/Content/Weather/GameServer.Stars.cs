using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Sternkarte (Paket Weather): zeichnen und an die Wand hängen. Das Fernrohr und der Blick auf die Karte brauchen den Server nicht
public sealed partial class GameServer
{
    /// <summary>Der Spieler hat lange genug gezeichnet: Aus der leeren Karte in der Hand wird eine Sternkarte, wenn er den Himmel wirklich sehen kann.</summary>
    internal void DrawStarMap(int player)
    {
        if (PlayerById(player) is not { } s || s.Dead || s.Inventory.SelectedStack.Id != SkyIds.BlankChart) return;
        if (StarRefusal(s) is { } no)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, no));
            return;
        }
        if (!Creative(s)) s.Inventory.TakeOne(s.Inventory.Selected);
        GiveOrDrop(s, new ItemStack(SkyIds.StarMap, 1), s.Position + new Vec3d(0, 1, 0), send: false);
        SendInventory(s);
    }

    private string? StarRefusal(PlayerSession s)
    {
        var head = (s.Position + new Vec3d(0, PlayerBody.EyeHeight, 0)).ToBlockPos();
        if (!Weather.UnderSky(_world, head.X, head.Y, head.Z)) return "Von hier siehst du den Himmel nicht.";
        return Stars.Seeing(_calendar, WeatherAt(head.X, head.Y, head.Z)) < Stars.ClearEnough ? "Dafür muss es Nacht und der Himmel klar sein." : null;
    }

    /// <summary>Die Karte hängt an der angeklickten Wand, sonst an der vor dem Spieler.</summary>
    private ushort? StarMapPlaceFor(BlockPos pos, int look, byte face, out string refusal)
    {
        int wall = face switch { 0 => 3, 1 => 1, 4 => 0, 5 => 2, _ => look };
        refusal = "Die Sternkarte braucht eine Wand.";
        return HoldsFlat(Behind(pos, wall), wall) ? (ushort)(SkyIds.StarMap + wall) : null;
    }

    /// <summary>Nach jedem Entfernen und Meißeln: Karten an dieser Wand fallen herunter.</summary>
    private void DropStarMapsFrom(BlockPos wall)
    {
        for (int facing = 0; facing < 4; facing++)
        {
            var (x, z) = Facings.Dir(facing);
            var at = wall.Offset(-x, 0, -z);
            if (_world.GetBlock(at) != SkyIds.StarMap + facing || HoldsFlat(wall, facing)) continue;
            SetPlant(at, BlockIds.Air);
            DropFromBlock(at, new ItemStack(SkyIds.StarMap, 1));
        }
    }
}
