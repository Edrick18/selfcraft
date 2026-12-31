using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Client;

/// <summary>Reittiere auf der Seite des Spiels: was sie tragen, wer darauf sitzt, und der eigene Ritt.</summary>
public sealed partial class GameClient
{
    /// <summary>Was die bekannten Reittiere tragen, wer darauf sitzt und wer mitreitet (0: niemand), nach der Nummer des Tiers.</summary>
    public Dictionary<int, (Tack Tack, int Rider, int Passenger)> MountStates { get; } = new();

    /// <summary>Welche Satteldecke jedes Reittier trägt (<see cref="Content.DecoBlankets.Code"/>).</summary>
    public Dictionary<int, byte> MountBlankets { get; } = new();

    /// <summary>Welche Laterne jedes Reittier am Hals trägt (0: keine).</summary>
    public Dictionary<int, ushort> MountLanterns { get; } = new();

    /// <summary>Das eigene Reittier (0: keines) und ob es gerade mit einem durchgeht.</summary>
    public int MountId { get; private set; }
    public bool MountWild { get; private set; }

    /// <summary>Das Tier, auf dem man hinten mitreitet (0: keines).</summary>
    public int PillionId { get; private set; }

    /// <summary>Wo das Reittier mit dem eigenen Medaillon steht, für die Karten; null ohne.</summary>
    public (float X, float Z)? MountMark { get; private set; }

    public MountBody MountBody { get; } = new();

    private double _mountSend, _mountIdle, _mountBuck, _mountTurn;
    private bool _mountFast;
    private MountMoveMsg? _mountSent;
    private readonly Random _mountRng = new();

    private const double MountSendEvery = 0.05, MountIdleEvery = 0.5;

    public void UseMount(int entity, bool sneak) => SendContent(new MountUseMsg(entity, sneak));

    public void LeaveMount() => SendContent(new MountLeaveMsg());

    public void CallMount() => SendContent(new MountCallMsg());

    public void ApplyMounts(ContentMsg msg)
    {
        switch (msg)
        {
            case MountStateMsg m:
                MountStates[m.Entity] = (m.Tack, m.Rider, m.Passenger);
                MountBlankets[m.Entity] = m.Blanket;
                MountGear[m.Entity] = (m.Right, m.Left, Content.Animals.Holders.IsBedroll(m.Bedroll) ? m.Bedroll : (ushort)0); // Content/Animals
                MountLanterns[m.Entity] = Tacks.IsLantern(m.Lantern) ? m.Lantern : (ushort)0;
                break;
            case MountMarkMsg m:
                MountMark = m.Has ? (m.X, m.Z) : null;
                break;
            case MountSeatMsg m:
                PillionId = m.Behind ? m.Entity : 0;
                MountId = m.Behind ? 0 : m.Entity;
                MountWild = m.Wild;
                Curb.Drop();
                if (m.Entity == 0 || m.Behind) break;
                (MountBody.Position, MountBody.Yaw, MountBody.Speed) = (m.Position, m.Yaw, 0);
                _mountSent = null;
                _mountSend = 0;
                break;
        }
    }

    /// <summary>Den eigenen Ritt ein Bild weiter rechnen und melden. Geht das Tier durch, lenkt es selbst.</summary>
    public void Ride(MountInput input, double dt)
    {
        if (MountId == 0 || dt <= 0 || !Entities.TryGetValue(MountId, out var e)) return;
        if (MountWild)
        {
            // es schlägt Haken auf der Stelle mehr, als dass es davonläuft
            if ((_mountBuck -= dt) <= 0)
            {
                _mountBuck = 0.5 + _mountRng.NextDouble() * 0.7;
                _mountTurn = _mountRng.NextDouble() < 0.5 ? -1 : 1;
                _mountFast = _mountRng.NextDouble() < 0.25;
            }
            input = new MountInput(1, _mountTurn, _mountFast, _mountRng.NextDouble() < 0.03);
        }
        else input = Reined(input); // GameClient.Curb.cs
        int steps = System.Math.Max(1, (int)System.Math.Ceiling(dt * 60 - 1e-6));
        for (int i = 0; i < steps; i++)
        {
            MountBody.Step(World, input, dt / steps);
            MountBody.RideDecks(World, dt / steps); // Aufzug
        }
        (e.Position, e.Yaw) = (MountBody.Position, (float)MountBody.Yaw);
        _mountSend -= dt;
        _mountIdle += dt;
        if (_mountSend > 0) return;
        _mountSend = System.Math.Max(0, _mountSend + MountSendEvery);
        var now = new MountMoveMsg(MountId, MountBody.Position, (float)MountBody.Yaw, (float)MountBody.Speed, MountBody.OnGround);
        if (now == _mountSent && _mountIdle < MountIdleEvery) return;
        _mountIdle = 0;
        _mountSent = now;
        SendContent(now);
    }
}
