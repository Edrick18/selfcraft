using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Client;

/// <summary>Eine Büchse der Rohrpost, wie das Spiel sie zeigt; zwischen den Meldungen fliegt sie von selbst weiter.</summary>
public sealed class ShownCapsule(CapsuleRun run)
{
    public CapsuleRun Run { get; } = run;
    public double Done { get; internal set; } = run.Done;
    public double Speed { get; internal set; } = run.Speed;

    /// <summary>Der Block, in dem sie gerade ist.</summary>
    public BlockPos Cell
    {
        get
        {
            var p = Run.Start;
            int n = System.Math.Clamp((int)(Done + 0.5), 0, Run.Way.Length);
            for (int i = 0; i < n; i++) p = World.PowerNet.Step(p, Run.Way[i]);
            return p;
        }
    }

    public (Vec3d At, Vec3d Way) Place => Tubes.Place(Run.Start, Run.Way, Done);
}

/// <summary>Rohrpost und Anschlüsse auf der Seite des Spiels.</summary>
public sealed partial class GameClient
{
    private readonly Dictionary<int, ShownCapsule> _capsules = new();

    public IReadOnlyDictionary<int, ShownCapsule> Capsules => _capsules;

    public void SetPipe(PipeSetting what, int value, string text = "") => SendContent(new PipeSettingMsg(what, value, text));

    internal void ApplyPipeline(ContentMsg msg)
    {
        switch (msg)
        {
            case CapsulesMsg m:
                foreach (var run in m.Runs) _capsules[run.Id] = new ShownCapsule(run);
                break;
            case CapsulePaceMsg m:
                foreach (var (id, done, speed) in m.Runs)
                    if (_capsules.TryGetValue(id, out var c)) (c.Done, c.Speed) = (done, speed);
                break;
            case CapsulesGoneMsg m:
                foreach (int id in m.Ids) _capsules.Remove(id);
                break;
        }
    }

    /// <summary>Jedes Bild: Die Büchsen fliegen weiter.</summary>
    public void GlideCapsules(double delta)
    {
        foreach (var c in _capsules.Values) c.Done = System.Math.Min(c.Run.Way.Length, c.Done + c.Speed * delta);
    }
}
