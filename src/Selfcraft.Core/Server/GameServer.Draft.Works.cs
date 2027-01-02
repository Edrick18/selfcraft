using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Schöpfrad und Pochwerk (<see cref="Draft"/>) am Server: hinstellen, öffnen, abbauen und das Wasser, das ein Schöpfrad in seine Rinne hebt.
/// Kraft, Wassernetz und der Takt des Pochwerks laufen mit den anderen Maschinen (GameServer.Mechanics.cs).
/// </summary>
public sealed partial class GameServer
{
    // ---------------- Hinstellen und Abbauen ----------------

    private bool PlaceWorks(BlockPos pos, ushort item, int look, ref ushort? id, ref string refusal)
    {
        if (Draft.IsScoop(item))
        {
            id = Draft.ScoopFor(_world, pos, look);
            return true;
        }
        if (!Draft.IsStampMill(item)) return false;
        var top = pos.Offset(0, 1, 0);
        if (!WorldConstants.IsInsideHeight(top.Y) || !_world.HasChunk(top.Chunk) || !BlockRegistry.Get(_world.GetBlock(top)).Replaceable
            || _players.Values.Any(p => !Spectating(p) && PlayerBody.Intersects(p.Position, top)))
        {
            refusal = $"Das {BlockRegistry.Get(BlockIds.StampMill).Name} braucht zwei freie Blöcke übereinander.";
            id = null;
        }
        else id = Draft.StampFor(_world, pos, look);
        return true;
    }

    private void WorksPlaced(BlockPos pos, ushort id)
    {
        if (!Draft.IsStampMill(id) || Draft.IsStampTop(id)) return;
        var top = pos.Offset(0, 1, 0);
        ushort upper = (ushort)(BlockIds.StampMillTop + Modern.FacingOf(id));
        _world.SetByPlayer(top, upper);
        BroadcastBlock(top, upper);
    }

    /// <summary>Eine Hälfte des Pochwerks ist weg: Die andere geht mit (ohne eigenen Fund), und was im Trog lag, fällt heraus.</summary>
    private void WorksRemoved(BlockPos pos, ushort removed)
    {
        if (!Draft.IsStampMill(removed)) return;
        bool wasTop = Draft.IsStampTop(removed);
        var other = pos.Offset(0, wasTop ? -1 : 1, 0);
        ushort id = _world.GetBlock(other);
        if (Draft.IsStampMill(id) && Draft.IsStampTop(id) != wasTop)
        {
            _world.SetByPlayer(other, BlockIds.Air);
            BroadcastBlock(other, BlockIds.Air);
        }
        DropContainerContents(Draft.StampFoot(pos, removed));
    }

    // ---------------- Leistung ----------------

    /// <summary>Wie schnell die Maschine hier arbeitet: 1 bei voller Kraft, weniger, wenn sie nicht für alle reicht, mehr hinter einem großen Zahnrad.</summary>
    private double WorksRate(BlockPos p) => RatioAt(p) * GearingAt(p);

    /// <summary>Was die Spieler zuletzt über die Leistung wissen (Tausendstel).</summary>
    private readonly Dictionary<BlockPos, ushort> _worksShown = new();

    /// <summary>Nach dem Kraftnetz: meldet allen, wenn ein Schöpfrad, Pochwerk, Walzwerk, eine Honigschleuder, Drehbank oder Presse schneller oder langsamer arbeitet als bisher.</summary>
    private void ShowWorksRates()
    {
        if (_catchingUp) return; // die nächste Runde danach holt es nach
        foreach (var p in _worksShown.Keys.Where(p => !_active.Contains(p) || !Shows(_world.GetBlock(p))).ToList()) Show(p, 0);
        foreach (var p in _active)
            if (Shows(_world.GetBlock(p))) Show(p, (ushort)System.Math.Clamp(System.Math.Round(WorksRate(p) * 1000), 0, ushort.MaxValue));

        static bool Shows(ushort id) => Draft.HasWorksShaft(id) || Rolling.HasShaft(id) || MachineTools.HasShaft(id) || Hives.IsExtractor(id) || Content.Wool.WoolIds.HasShaft(id) || Content.StudioIds.HasShaft(id) || Content.KilnIds.HasShaft(id) || Content.PreserveIds.IsSeamer(id) || Content.PipeIds.HasShaft(id) || Content.GameIds.HasShaft(id);

        void Show(BlockPos p, ushort rate)
        {
            if (_worksShown.GetValueOrDefault(p) == rate) return;
            if (rate == 0) _worksShown.Remove(p);
            else _worksShown[p] = rate;
            SendToAll(new WorksRateMsg(p, rate));
        }
    }

    private void SendWorksRates(PlayerSession s)
    {
        foreach (var (p, rate) in _worksShown) s.Conn.Send(new WorksRateMsg(p, rate));
        SendSteam(s); // Druck der Dampfkessel und die Dampfhämmer (GameServer.Steam.cs)
    }

    // ---------------- Wasser ----------------

    /// <summary>Speist der Block ein Wassernetz (Pumpe, Schöpfrad)?</summary>
    private static bool GivesWater(ushort id) => Facings.Base(id) == BlockIds.Pump || Draft.IsScoop(id) || Content.PipeIds.IsTap(id) && Content.PipeIds.TapOf(id) == Content.TapKind.Outlet;

    /// <summary>Liter je Minute, die er gerade hineingibt: nach seiner Kraft und nur aus Wasser.</summary>
    private double WaterGiven(BlockPos p, ushort id) =>
        Content.PipeIds.IsTap(id) ? _tapFlow.GetValueOrDefault(p) : // aus dem Lager (Content/Pipeline)
        Draft.IsScoop(id) ? Draft.ScoopCheck(_world, p, id, out _) == ScoopTrouble.None ? Draft.ScoopFlow * WorksRate(p) : 0
        : NextToLiquid(p) ? WaterNet.PumpFlow * RatioAt(p) : 0;

    /// <summary>
    /// Steigt das Wasser aus diesem Teil auch nach oben? Nur, wo eine Pumpe drückt; was ein Schöpfrad gehoben hat, läuft waagerecht und abwärts,
    /// und aus einer offenen Rinne steigt gar nichts.
    /// </summary>
    private static bool RunsUp(ushort id, bool pressed) => pressed && !Draft.IsFlume(id);

    /// <summary>Wohin das Wasser in jeder nassen Rinne läuft (Blickrichtung), nur fürs Bild.</summary>
    private readonly Dictionary<BlockPos, int> _flumeRuns = new();

    /// <summary>
    /// Laufrichtung in dieser Rinne: zum Nachbarn, den das Wasser von hier aus als Nächstes erreicht, am Ende der Leitung weiter in der Richtung,
    /// aus der es kommt. <paramref name="rank"/>: Abstand zur Quelle.
    /// </summary>
    private int FlumeRuns(BlockPos pos, Dictionary<BlockPos, int> rank)
    {
        ushort id = _world.GetBlock(pos);
        int here = rank[pos];
        for (int step = 1; step >= -1; step -= 2)
            for (int f = 0; f < 4; f++)
            {
                int d = PowerNet.FacingDir(step > 0 ? f : f + 2);
                var n = PowerNet.Step(pos, d);
                if (rank.GetValueOrDefault(n, -9) == here + step && WaterNet.Connects(id, d, _world.GetBlock(n))) return f;
            }
        foreach (var hub in Draft.WaterJumps(_world, pos, id)) return Facings.Of(_world.GetBlock(hub));
        return 0;
    }
}
