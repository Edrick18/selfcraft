using Selfcraft.Core.Audio;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Moderne, Gruppe „Glas und Gold“ (<see cref="Glazing"/>). Aufgerufen wird alles aus GameServer.Modern.cs.</summary>
public sealed partial class GameServer
{
    /// <summary>Rechtsklick auf einen Block; <c>true</c>, wenn hier etwas geschah. Kommt für jeden Block dran, also zuerst prüfen, ob er oder das Ding in der Hand gemeint ist.</summary>
    private bool UseGlazing(PlayerSession s, BlockPos pos, ushort id, bool sneak)
    {
        if (!Glazing.IsCasement(id) && !Glazing.IsVent(id)) return false; // die Fenster je Epoche: UseWindow (Content/Handcraft)
        bool open = !Glazing.IsOpen(id) && !Glazing.IsOpenVent(id);
        ushort next = Modern.With(id, open);
        if (InWindow(pos, next)) return true; // niemanden einklemmen
        _world.SetByPlayer(pos, next);
        BroadcastBlock(pos, next);
        EmitSound(open ? Sound.DoorOpen : Sound.DoorClose, pos.Center, 0.5f, 1.2f); // leichter und heller als eine Tür
        return true;
    }

    /// <summary>Steht jemand dort, wo das Fenster in dieser Stellung wäre?</summary>
    private bool InWindow(BlockPos pos, ushort id)
    {
        const double slack = 0.02; // wer sich nur anlehnt, steht nicht darin
        bool Touches(Vec3d feet, double half, double height) => Glazing.SolidIn(_world, id, pos.X, pos.Y, pos.Z,
            feet.X - half + slack, feet.Y + slack, feet.Z - half + slack, feet.X + half - slack, feet.Y + height - slack, feet.Z + half - slack);
        return _players.Values.Any(p => !p.Dead && !Spectating(p) && Touches(p.Position, PlayerBody.HalfWidth, PlayerBody.Height))
               || _entities.All.Any(e => !e.Removed && (e.Def is not null || e.Kind == EntityKind.Cart || e.Wagon is not null) && Touches(e.Body.Position, e.Body.HalfWidth, e.Body.Height));
    }

    /// <summary>Setzen: <c>true</c>, wenn die Gruppe selbst entscheidet (dann gilt <paramref name="id"/>, null mit <paramref name="refusal"/>).</summary>
    private bool PlaceGlazing(PlayerSession s, BlockPos pos, ushort item, int look, byte face, ref ushort? id, ref string refusal)
    {
        if (!Glazing.IsGlazed(item) && !Glazing.IsVent(item)) return false;
        id = Glazing.Place(_world, pos, item, look, face, s.Position);
        return true;
    }

    /// <summary>Bleiglasfenster (<see cref="LeadedGlass"/>): Die Achse richtet sich nach Nachbarfenstern, Mauern oder dem Blick.</summary>
    private ushort? LeadedPlaceFor(PlayerSession s, BlockPos pos, ushort item, byte face, out string refusal)
    {
        refusal = "";
        return Glazing.Place(_world, pos, item, Doors.FacingFromYaw(s.Yaw), face, s.Position);
    }

    /// <summary>Der Block steht; weitere Teile dazusetzen.</summary>
    private void GlazingPlaced(PlayerSession s, BlockPos pos, ushort id) { }

    /// <summary>Der Block ist weg; was dazugehörte, mitnehmen.</summary>
    private void GlazingRemoved(BlockPos pos, ushort removed) { }

    /// <summary>In jedem Takt.</summary>
    private void TickGlazing() { }

    /// <summary>So viele Watt will das Gerät (<see cref="ElectricPart.Device"/>) oder gibt der Erzeuger (<see cref="ElectricPart.Solar"/>).</summary>
    private double GlazingWatts(BlockPos p, ushort id) => 0;

    /// <summary>Das Gerät bekommt seinen Strom, zweimal je Sekunde.</summary>
    private void ServeGlazing(BlockPos p, ushort id, GridShare share, double dt) => SetElectric(p, id, share.Enough);

    /// <summary>Erste Zeile im Fenster; null nimmt die gewöhnliche („Braucht 60 W“).</summary>
    private string? GlazingText(BlockPos p, ushort id, GridShare g) => null;
}
