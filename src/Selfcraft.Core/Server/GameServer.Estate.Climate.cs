using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Moderne, Gruppe „Hof von allein“: das Klimagerät im Raumklima (GameServer.Thermal.cs). Es ist Heizer und Kühler mit Wunschtemperatur (in
/// Setting); beim Kühlen gibt es die Wärme auf der anderen Seite seiner Wand ab, wie der Kühler in RimWorld.
/// </summary>
public sealed partial class GameServer
{
    private bool ClimateRuns(BlockPos unit) => ContainerAt(unit) is { Kind: ContainerKind.Climate, Lit: true };

    private double ClimateUnitWatts(BlockPos p)
    {
        if (ContainerAt(p) is not { } c || ClimateRoomAt(p) is not { IsRoom: true } room) return Estate.ClimateIdleWatts;
        AirRoom(room);
        return Estate.ClimateWatts(ClimateNeed(room, ClimateTarget(c)));
    }

    /// <summary>Welchen Teil ihrer Leistung die Geräte im Raum brauchen, um ihn auf <paramref name="target"/> zu bringen und zu halten (0 bis 1).</summary>
    private double ClimateNeed(ClimateRoom room, double target)
    {
        if (System.Math.Abs(room.State.T - target) > Estate.ClimateSlack) return 1;
        double loss = System.Math.Abs(Thermal.Loss(target, LinksOf(room, Outdoor(room))));
        return System.Math.Min(1, loss / (System.Math.Max(1, room.Units.Count) * Estate.ClimatePower));
    }

    /// <summary>Wunschtemperatur; ein frisch gesetztes Gerät weiß noch keine.</summary>
    private static int ClimateTarget(BlockContainer c) => c.Phase == 1 ? c.Setting : Estate.StartTarget;

    /// <summary>Das Gerät bekommt seinen Strom. Mehrere Geräte in einem Raum helfen sich und haben denselben Wunsch.</summary>
    private void ServeClimate(BlockPos p, ushort id, GridShare share, double dt)
    {
        if (ContainerAt(p) is not { } c) return;
        var room = ClimateRoomAt(p);
        if (c.Phase == 0) // frisch gesetzt: übernimmt den Wunsch eines Geräts, das schon im Raum steht
            (c.Phase, c.Setting) = (1, room.Units.Select(ContainerAt).FirstOrDefault(o => o is { Phase: 1 })?.Setting ?? Estate.StartTarget);
        c.Lit = share.Enough;
        int facing = Modern.FacingOf(id);
        if (!room.IsRoom)
        {
            c.Temperature = AirTemperature(p.X, p.Y, p.Z);
            SetElectricBlock(p, id, Estate.ClimateBlock(facing, Estate.Standing(id), Estate.Heats(id), on: false));
            return;
        }
        if (ContainerAt(room.Units[0]) is { Phase: 1 } lead) c.Setting = lead.Setting;
        AirRoom(room);
        c.Temperature = room.State.T;
        double need = ClimateNeed(room, c.Setting);
        bool works = need > 0.02;
        // unter der Wunschtemperatur heizt es, darüber kühlt es; am Ziel zählt, wohin die Wand zieht
        bool heats = System.Math.Abs(room.State.T - c.Setting) > Estate.ClimateSlack ? room.State.T < c.Setting : Thermal.Loss(c.Setting, LinksOf(room, Outdoor(room))) > 0;
        SetElectricBlock(p, id, Estate.ClimateBlock(facing, Estate.Standing(id), works ? heats : Estate.Heats(id), share.Enough && works));
    }

    /// <summary>Wunschtemperatur aus dem Fenster, für alle Geräte im Raum.</summary>
    private void SetClimateTarget(BlockContainer c, int value)
    {
        value = System.Math.Clamp(value, Estate.MinTarget, Estate.MaxTarget);
        (c.Phase, c.Setting) = (1, value);
        foreach (var unit in ClimateRoomAt(c.Pos).Units)
            if (ContainerAt(unit) is { Kind: ContainerKind.Climate, Phase: 1 } other) other.Setting = value;
    }

    /// <summary>
    /// Die Stelle hinter der Wand, an der das Gerät seine Wärme abgibt: hinter der Wand, zu der es zeigt, ein oder zwei Blöcke dick. Ohne Wand in seinem
    /// Rücken null: Dann geht sie verloren.
    /// </summary>
    private BlockPos? HotSide(BlockPos unit)
    {
        var dir = PowerNet.FacingDir(Modern.FacingOf(_world.GetBlock(unit)));
        var p = PowerNet.Step(unit, dir);
        if (!Rooms.IsWall(_world.GetBlock(p))) return null;
        p = PowerNet.Step(p, dir);
        return Rooms.IsWall(_world.GetBlock(p)) ? PowerNet.Step(p, dir) : p;
    }

    /// <summary>Wie warm es auf der warmen Seite der Geräte ist: im Raum dahinter seine Luft, sonst die draußen.</summary>
    private double HotSideTemperature(ClimateRoom room, double outdoor)
    {
        if (HotSide(room.Units[0]) is { } hot && !Rooms.IsWall(_world.GetBlock(hot)) && ClimateRoomAt(hot) is { IsRoom: true } back && back.State != room.State
            && !double.IsNaN(back.State.T)) return back.State.T;
        return outdoor;
    }

    /// <summary>Was die kühlenden Geräte aus dem Raum geholt haben, kommt mit ihrer Antriebswärme auf der anderen Seite wieder heraus.</summary>
    private void WasteHeat(ClimateRoom room, IReadOnlyList<HeatSource> sources, double[] used, double hours, double was)
    {
        if (room.Units.Count == 0) return;
        double taken = 0;
        for (int i = 0; i < sources.Count; i++)
            if (sources[i].Power < 0 && used[i] > 0 && sources[i].Power <= -Estate.ClimatePower / 100) taken += used[i] * -sources[i].Power * hours;
        if (taken <= 0 || IceWatts(room) > 0 || HotSide(room.Units[0]) is not { } hot || Rooms.IsWall(_world.GetBlock(hot))) return;
        if (ClimateRoomAt(hot) is not { IsRoom: true } back || back.State == room.State) return;
        AirRoom(back);
        back.State.T = System.Math.Min(Estate.HotSideLimit, back.State.T + Thermal.CoolerWaste * taken / System.Math.Max(1, back.Info.Cells));
    }

    private string ClimateText(BlockPos p)
    {
        if (ContainerAt(p) is not { } c) return "";
        double air = AirTemperature(p.X, p.Y, p.Z);
        var room = ClimateRoomAt(p);
        if (!room.IsRoom) return "Kein geschlossener Raum";
        AirRoom(room);
        int target = ClimateTarget(c);
        // was die Geräte mit voller Leistung auf Dauer schaffen
        double full = room.Units.Count * Estate.ClimatePower;
        double reach = Thermal.Step(room.State.T, 240, room.Info.Cells, LinksOf(room, Outdoor(room)), [new(-full, target), new(full, target)]);
        string kind = room.Greenhouse ? "Gewächshaus" : "Raum";
        return $"{kind}, {room.Info.Cells} Blöcke: {Degrees(room.State.T)}, draußen {Degrees(air)}"
            + (System.Math.Abs(reach - target) >= 1 ? $"\nSchafft hier höchstens {Degrees(reach)}" : "");
    }

    /// <summary>„−4 °C“, ohne „−0“.</summary>
    private static string Degrees(double t) => $"{System.Math.Round(t) + 0.0:0} °C".Replace('-', '−');
}
