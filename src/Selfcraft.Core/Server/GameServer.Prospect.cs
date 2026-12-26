using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Erzsuche: was alle Mittel gemeinsam brauchen. Die Mittel selbst stehen in GameServer.Prospect.*.cs.</summary>
public sealed partial class GameServer
{
    /// <summary>Stufen aller Erze an dieser Stelle; leergeräumte Lager zählen nicht mehr.</summary>
    private byte[] TracesAt(int x, int z) => OreTraces.At(_world.Generator, x, z, IsMinedOut);

    /// <summary>Dasselbe für die Waschpfanne: Am Fluss kommen die Körner auch von oben.</summary>
    private byte[] PanTracesAt(int x, int z) => OreTraces.ForPan(_world.Generator, x, z, IsMinedOut);

    /// <summary>
    /// Ist von diesem Lager nichts mehr übrig? Nachsehen lässt sich das nur, wo die Welt geladen ist; sonst gilt es als unberührt.
    /// </summary>
    private bool IsMinedOut(Deposit core) =>
        // Erst der Kern, dann der Zuwachs rings um ihn: Meist liegt im Kern noch Erz, und die Suche ist schnell fertig
        IsEmptied(core, core) && IsEmptied(core, _world.Generator.Grown(core));

    /// <summary>Liegt im Umriss <paramref name="d"/> kein Erz der Art von <paramref name="core"/> mehr?</summary>
    private bool IsEmptied(Deposit core, Deposit d)
    {
        int s = WorldConstants.ChunkSize, hx = d.HalfX, hz = d.HalfZ;
        for (int z = d.Z - hz; z < d.Z + hz + s; z += s)
        for (int y = d.Y - d.RadiusV; y < d.Y + d.RadiusV + s; y += s)
        for (int x = d.X - hx; x < d.X + hx + s; x += s)
        {
            var corner = new BlockPos(System.Math.Min(x, d.X + hx), System.Math.Min(y, d.Y + d.RadiusV), System.Math.Min(z, d.Z + hz));
            if (WorldConstants.IsInsideHeight(corner.Y) && !_world.HasChunk(corner.Chunk)) return false;
        }
        int kind = OreTraces.KindOf(core.Kind);
        for (int y = d.Y - d.RadiusV; y <= d.Y + d.RadiusV; y++)
        for (int z = d.Z - hz; z <= d.Z + hz; z++)
        for (int x = d.X - hx; x <= d.X + hx; x++)
            if (OreScan.KindOf(_world.GetBlock(x, y, z)) == kind) return false;
        return true;
    }

    /// <summary>Jedes Mittel meldet hier seine fertige Probe; sie kommt von selbst auf die Karte des Spielers (GameServer.Marks.cs).</summary>
    private void RecordSample(PlayerSession s, OreSample sample) => OnSample(s, sample);

    partial void OnSample(PlayerSession s, OreSample sample);

    /// <summary>Stufen an dieser Stelle, wie die Werkzeuge sie sehen, oder wie die Waschpfanne (Tests und Probelauf).</summary>
    public byte[] TracesForTest(int x, int z, bool pan = false)
    {
        byte[] levels = [];
        RunOnTick(() => levels = pan ? PanTracesAt(x, z) : TracesAt(x, z));
        return levels;
    }
}
