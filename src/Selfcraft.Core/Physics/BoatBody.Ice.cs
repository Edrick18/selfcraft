using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Physics;

/// <summary>
/// Eis und Schollen am Rumpf. Ein Eisbrecher unter Dampf fährt durch Eis, das nachgibt (<see cref="IceFloes.Breaks"/>), und merkt sich selbst,
/// welche Stellen er berührt hat: Widerstand und Durchlass hängen nur daran, nie an der Antwort des Servers, der die Schollen daraus macht.
/// </summary>
public sealed partial class BoatBody
{
    /// <summary>So weit vor dem Rumpf merkt er sich Eis (Blöcke); weiter, als der Server voraus bricht (<c>GameServer.Boats.Ice.cs</c>).</summary>
    private const double FeelAhead = 1.2, FeelBeside = 0.4;

    /// <summary>Nach so viel Weg wird neu getastet; so weit hinter dem Bug ist eine Stelle durchbrochen; ab diesem Abstand ist sie vergessen.</summary>
    private const double FeelEvery = 0.15, BrokenBehind = 1.3, ForgetFrom = 3;

    /// <summary>
    /// Kraft, die das Brechen über die ganze Breite kostet, in Tempo je Sekunde: fest und je Block Tempo. Unter vollem Dampf bleiben damit etwa
    /// drei Blöcke je Sekunde, mit halbem kriecht er.
    /// </summary>
    private const double IceForce = 0.9, IceDrag = 0.263;

    /// <summary>So viel träger dreht er, während er bricht.</summary>
    private const double IceTurn = 0.45;

    [System.Flags]
    private enum Touch : byte
    {
        Under = 1,    // der Rumpf war schon darin: bleibt frei, auch wenn der Dampf ausgeht
        Broken = 2,   // der Bug ist hindurch und hat nichts mehr zu brechen
        Answered = 4, // die Welt zeigt dort kein Eis mehr
    }

    private readonly Dictionary<BlockPos, Touch>? _ice = def.BreaksIce ? [] : null;
    private double _felt = FeelEvery;
    private int _heading = 1;

    /// <summary>Hat er genug Dampf, um Eis zu brechen? Setzt jeder Schritt aus der Leistung; der Server für Meldungen des Fahrers selbst.</summary>
    public bool Steam { get; set; }

    /// <summary>Welcher Teil der Breite gerade Eis bricht (0 bis 1), und welcher durch Schollen schiebt.</summary>
    public double Breaking { get; private set; }
    public double Floes { get; private set; }

    /// <summary>Stellen am Bug, an denen er auf Eis trifft: rechts als Anteil der halben Breite, voraus ab der Bugspitze in Blöcken.</summary>
    private static readonly (double X, double Ahead)[] BowPoints = [(0, 0.15), (-0.4, 0), (0.4, 0), (-0.8, -0.6), (0.8, -0.6)];

    /// <summary>Höhe des Wasserblocks, in dem er liegt; das Eis liegt auf derselben.</summary>
    private int WaterLine(Vec3d at) => (int)System.Math.Floor(at.Y + Def.Draft - 0.4);

    /// <summary>Gibt dieses Eis dem Rumpf nach?</summary>
    private bool Yields(IBlockAccess world, BlockPos pos, ushort id) =>
        _ice is not null && BlockIds.IsIce(id)
        && (_ice.TryGetValue(pos, out var touch) && (touch & Touch.Under) != 0 || Steam && IceFloes.Breaks(world, pos.X, pos.Y, pos.Z));

    /// <summary>Tasten, was vor dem Bug und unter dem Rumpf liegt. Kostet nur etwas, solange sich das Boot bewegt.</summary>
    private void Feel(IBlockAccess world, BoatInput input, double dt)
    {
        bool steam = Def.BreaksIce && input.Power >= IceFloes.SteamFrom;
        int heading = Speed > 0.05 ? 1 : Speed < -0.05 ? -1 : input.Forward < 0 ? -1 : 1;
        _felt += (System.Math.Abs(Speed) + System.Math.Abs(Slide) + System.Math.Abs(Spin) * Def.HalfLength) * dt;
        bool look = _felt >= FeelEvery || steam != Steam || heading != _heading;
        (Steam, _heading) = (steam, heading);
        if (look)
        {
            _felt = 0;
            if (_ice is not null) FeelIce(world);
            Floes = BowShare(world, (w, p) => IceFloes.Is(w.GetBlock(p.X, p.Y, p.Z)));
        }
        double share = _ice is not { Count: > 0 } ? 0 : BowShare(world, (_, p) => _ice.TryGetValue(p, out var touch) && (touch & Touch.Broken) == 0);
        Breaking += (share - Breaking) * System.Math.Min(1, 8 * dt);
        if (Breaking < 0.01) Breaking = 0;
    }

    private double BowShare(IBlockAccess world, Func<IBlockAccess, BlockPos, bool> at)
    {
        int n = 0, y = WaterLine(Position);
        foreach (var (x, ahead) in BowPoints)
        {
            var p = Boats.ToWorld(Position, Yaw, new Vec3d(x * Def.HalfWidth, 0, -_heading * (Def.HalfLength + ahead)));
            if (at(world, new BlockPos((int)System.Math.Floor(p.X), y, (int)System.Math.Floor(p.Z)))) n++;
        }
        return (double)n / BowPoints.Length;
    }

    private void FeelIce(IBlockAccess world)
    {
        int y = WaterLine(Position);
        foreach (var pos in _ice!.Keys.ToArray())
        {
            var touch = _ice[pos];
            bool ice = BlockIds.IsIce(world.GetBlock(pos.X, pos.Y, pos.Z));
            var at = Boats.ToBoat(Position, Yaw, pos.Center);
            bool far = System.Math.Abs(at.X) > Def.HalfWidth + ForgetFrom || System.Math.Abs(at.Z) > Def.HalfLength + ForgetFrom;
            if (far || pos.Y != y || ice && (touch & Touch.Answered) != 0) { _ice.Remove(pos); continue; } // auch: wieder zugefroren
            _ice[pos] = touch | (ice ? 0 : Touch.Answered) | (-_heading * at.Z < Def.HalfLength - BrokenBehind ? Touch.Broken : 0);
        }
        if (Steam)
            foreach (var pos in Cells(Position, Yaw, y, _heading, FeelAhead, FeelBeside))
                if (!_ice.ContainsKey(pos) && IceFloes.Breaks(world, pos.X, pos.Y, pos.Z))
                    _ice[pos] = -_heading * Boats.ToBoat(Position, Yaw, pos.Center).Z < Def.HalfLength - BrokenBehind ? Touch.Broken : 0;
        if (_ice.Count == 0) return;
        foreach (var pos in Cells(Position, Yaw, y, _heading, 0, 0))
            if (_ice.TryGetValue(pos, out var touch)) _ice[pos] = touch | Touch.Under;
    }

    /// <summary>
    /// Die Blöcke der Höhe <paramref name="y"/>, die der Rumpf berührt, läge er dort: das gedrehte Rechteck, um <paramref name="ahead"/> nach vorn
    /// (<paramref name="heading"/> −1: nach hinten) und <paramref name="beside"/> zu den Seiten verlängert.
    /// </summary>
    public IEnumerable<BlockPos> Cells(Vec3d at, double yaw, int y, int heading, double ahead, double beside)
    {
        double sin = System.Math.Sin(yaw), cos = System.Math.Cos(yaw), wide = Def.HalfWidth + beside, half = Def.HalfLength + ahead / 2;
        double mx = at.X - sin * heading * ahead / 2, mz = at.Z - cos * heading * ahead / 2; // Mitte des verlängerten Rechtecks
        double ex = wide * System.Math.Abs(cos) + half * System.Math.Abs(sin), ez = wide * System.Math.Abs(sin) + half * System.Math.Abs(cos);
        double corner = (System.Math.Abs(cos) + System.Math.Abs(sin)) / 2; // halbe Breite eines Blocks, quer zum Boot gemessen
        for (int z = (int)System.Math.Floor(mz - ez); z <= (int)System.Math.Floor(mz + ez); z++)
        for (int x = (int)System.Math.Floor(mx - ex); x <= (int)System.Math.Floor(mx + ex); x++)
        {
            double dx = x + 0.5 - mx, dz = z + 0.5 - mz;
            if (System.Math.Abs(cos * dx - sin * dz) < wide + corner && System.Math.Abs(sin * dx + cos * dz) < half + corner) yield return new BlockPos(x, y, z);
        }
    }

    /// <summary>Eis, das nachgibt, trägt ihn wie Wasser: So hoch steht dessen Fläche, null ohne solches Eis.</summary>
    private double? IceSurface(IBlockAccess world, Vec3d p)
    {
        if (_ice is null) return null;
        var pos = p.ToBlockPos();
        for (int up = 1; up >= -1; up--)
        {
            var at = pos.Offset(0, up, 0);
            if (Yields(world, at, world.GetBlock(at.X, at.Y, at.Z))) return at.Y + BlockRegistry.LiquidHeight(BlockIds.Water);
        }
        return null;
    }

    /// <summary>Das Brechen frisst Fahrt, schiebt aber nie zurück.</summary>
    private void BrakeInIce(double dt)
    {
        if (Breaking == 0) return;
        double most = Breaking * (IceForce + IceDrag * System.Math.Abs(Speed)) * dt;
        Speed -= System.Math.Clamp(Speed, -most, most);
    }
}
