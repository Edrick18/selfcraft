using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Zeigt fallenden Sand und Kies. Der Block sieht aus wie der liegende und bewegt sich mit demselben <see cref="FallingBody"/> wie auf dem
/// Server, darum weich. Die Netze der Chunks entstehen erst etwas nach der Blockänderung: Bis der liegende Block aus dem Netz verschwunden
/// ist, bleibt der fallende unsichtbar, und nach dem Landen bleibt er stehen, bis das Netz ihn zeigt. Beides wechselt im selben Bild
/// (<see cref="Step"/> läuft gleich nach <see cref="WorldRenderer.Update"/>), so gibt es weder ein Loch noch einen doppelten Block.
/// </summary>
public partial class FallingRenderer(GameClient client, WorldRenderer renderer) : Node3D
{
    private sealed class Visual
    {
        public required ClientEntity Thing;
        public required MeshInstance3D Node;
        public required FallingBody Body;
        public Vec3d Current, Behind; // Behind: um so viel hinkt das Bild dem Körper nach, weil es erst später sichtbar wurde
        public bool Follow;           // nur noch dem Server nach: Er war schon unterwegs, oder die Rechnung hier wich ab
        public double Lead = ServerLead; // so lange wartet die Rechnung hier noch, damit sie dem Server nicht vorauseilt
        public double Rested;         // so lange liegt er hier schon, ohne dass der Server davon weiß
        public int? Freed, Placed;    // Stand der Netze, als er sich löste und als er landete
        public BlockPos At;           // hier ist er gelandet
        public double Waits;          // so lange wartet er schon auf das Netz
        public bool Gone;             // der Server hat ihn schon weggeräumt
        public readonly Vector2[] Light = new Vector2[Sides.Length]; // je Seite: Himmel und Fackel, 0 bis 15
        public bool Lit;
    }

    // So lange wartet das Bild höchstens auf das Netz (Sekunden); nur falls der Chunk gar nicht mehr gebaut wird
    private const double MostWait = 1.0;

    // Nach einem Ruckler holt die Rechnung bis zu so viel nach (Sekunden), in Schritten wie der Takt des Servers. Was über einen gewöhnlichen
    // Schritt hinausgeht, nur solange der Block noch hinter dem Server herhinkt: Vielleicht hat er sich erst während des Rucklers gelöst
    private const double MostCatchUp = 1.0, CatchUpStep = 0.05, MostStep = 0.1;

    // Der Server rechnet in Takten und meldet erst danach: Um so viel (Sekunden) liefe das Bild ihm sonst voraus
    private const double ServerLead = 0.02;

    // Reihenfolge wie im Shader: +X, −X, +Z, −Z, oben, unten
    private static readonly (int X, int Y, int Z)[] Sides = [(1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1), (0, 1, 0), (0, -1, 0)];

    private readonly Dictionary<int, Visual> _visuals = new();
    private Vector2 _lastLight = new(15, 0);
    private ulong _lastStep;

    public int Count => _visuals.Count;

    /// <summary>Ein Block hat sich hier gelöst; Stelle, Blockart und Licht (0–15) für den Staub.</summary>
    public event Action<BlockPos, ushort, (byte, byte)>? Loosened;

    /// <summary>Ein Block ist hier gelandet.</summary>
    public event Action<BlockPos, ushort, (byte, byte)>? Landed;

    /// <summary>
    /// Für den Probelauf: wie viele Bilder schon ins Netz gewechselt sind, wie viele davon mehr als einen halben Block weit sprangen, der
    /// größte Sprung (Blöcke), und wie oft das Warten auf das Netz zu lang wurde.
    /// </summary>
    public (int All, int Jumped, double Most, int Late) SwitchesForTest { get; private set; }

    /// <summary>Für den Probelauf: wo die sichtbaren Bilder gerade sind.</summary>
    public IEnumerable<Vec3d> ShownForTest => _visuals.Values.Where(v => v.Node.Visible).Select(v => v.Current);

    public void Add(ClientEntity e)
    {
        if (_visuals.Remove(e.Id, out var old)) old.Node.QueueFree();
        var from = e.Position.ToBlockPos();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, WorldRenderer.ToArrays(ChunkMesher.Loose(e.ItemId, from)).ToGodot());
        mesh.SurfaceSetMaterial(0, BlockMaterials.Opaque);
        bool onItsWay = e.Count == 0 || client.World.GetBlock(from) != e.ItemId; // erst mitten im Fall in Sicht gekommen
        var v = new Visual
        {
            Thing = e, Body = new FallingBody(from, e.Count < 2 ? -1 : e.Count - 2), Follow = e.Count == 0, Current = e.Position,
            Node = new MeshInstance3D { Mesh = mesh, Visible = onItsWay, CastShadow = GeometryInstance3D.ShadowCastingSetting.On },
        };
        AddChild(v.Node);
        _visuals[e.Id] = v;
        renderer.LitChunks.Add(from.Chunk); // das Netz, das jetzt gebaut wird, bringt auch sein Licht mit
        Place(v);
    }

    /// <summary>Falsch, wenn das kein fallender Block war. Ein gelandeter bleibt noch, bis das Netz ihn zeigt.</summary>
    public bool Remove(int id)
    {
        if (!_visuals.TryGetValue(id, out var v)) return false;
        v.Gone = true;
        return true;
    }

    /// <summary>Wahr, wenn sich hier gerade ein Block gelöst hat: Dann zerfällt nichts, es rieselt nur.</summary>
    public bool OnBlockChanged(BlockPos pos, ushort now)
    {
        foreach (var v in _visuals.Values)
        {
            if (v.Freed is null && v.Placed is null && v.Body.From == pos && now != v.Thing.ItemId)
            {
                v.Freed = renderer.Stamp;
                Loosened?.Invoke(pos, v.Thing.ItemId, LightOf(v));
                return true;
            }
            if (v.Placed is null && now == v.Thing.ItemId && v.Thing.Position.ToBlockPos() == pos)
            {
                (v.Placed, v.At, v.Waits) = (renderer.Stamp, pos, 0);
                Landed?.Invoke(pos, now, LightOf(v));
                return false;
            }
        }
        return false;
    }

    /// <summary>Steckt das Auge gerade in einem fallenden Block? Dann dieser Block, sonst Luft.</summary>
    public ushort Covering(Vec3d eye)
    {
        foreach (var v in _visuals.Values)
            if (v.Node.Visible && Math.Abs(eye.X - v.Current.X) < 0.5 && Math.Abs(eye.Z - v.Current.Z) < 0.5 && eye.Y > v.Current.Y && eye.Y < v.Current.Y + 1) return v.Thing.ItemId;
        return BlockIds.Air;
    }

    /// <summary>
    /// Einmal je Bild, gleich nachdem neue Netze zu sehen sind. Die Zeit misst er selbst: Nach einem langen Bild meldet Godot höchstens etwa
    /// 0,13 s (acht Schritte der Physik), der Server ist dann aber weiter.
    /// </summary>
    public void Step()
    {
        ulong now = Time.GetTicksUsec();
        double dt = Math.Min((now - _lastStep) / 1e6, MostCatchUp);
        _lastStep = now;
        renderer.LitChunks.Clear();
        if (_visuals.Count == 0) return;
        var tops = new Dictionary<(int, int), double>(); // wie auf dem Server: in einer Säule fällt keiner in den nächsten hinein
        int searches = 0;
        foreach (var (id, v) in _visuals.OrderBy(x => x.Value.Body.Y).ToList())
        {
            var (e, body) = (v.Thing, v.Body);
            if (v.Placed is { } placed)
            {
                v.Waits += Math.Min(dt, MostStep);
                bool shown = renderer.Shows(v.At, placed), late = v.Waits > MostWait;
                if (v.Gone && (shown || late))
                {
                    double jump = v.Node.Visible && dt <= MostStep ? (v.Current - Bottom(v.At)).Length : 0; // stand das Bild selbst, ist er eben weiter
                    var so = SwitchesForTest;
                    SwitchesForTest = (so.All + 1, so.Jumped + (jump > 0.5 ? 1 : 0), Math.Max(so.Most, jump), so.Late + (shown ? 0 : 1));
                    Free(id, v);
                    continue;
                }
                // Das letzte Stück bis auf den Boden; wer während eines Rucklers fiel oder noch gar nicht zu sehen war, liegt gleich dort
                if (dt > MostStep || !v.Node.Visible) v.Current = Bottom(v.At);
                else Fall(v, Bottom(v.At), Math.Max(body.Speed, 6) * dt);
            }
            else if (v.Gone)
            {
                Free(id, v); // zerfallen oder außer Sicht
                continue;
            }
            else if (v.Follow) v.Current += (e.Position - v.Current) * Math.Min(1, dt * 12);
            else
            {
                var column = (body.Cell.X, body.Cell.Z);
                double wait = Math.Min(v.Lead, dt);
                v.Lead -= wait;
                bool down = v.Rested > 0;
                double done = 0;
                for (double left = dt - wait; !down && left > 0 && (done < MostStep || Way(body, body.Position) < Way(body, e.Position)); left -= CatchUpStep, done += CatchUpStep)
                    down = body.Step(client.World, Math.Min(left, CatchUpStep), tops.GetValueOrDefault(column, double.MinValue));
                if (down) v.Rested += Math.Min(dt, MostStep);
                tops[column] = body.Y + 1;
                v.Behind *= Math.Exp(-14 * dt); // holt weich auf
                v.Current = body.Position + v.Behind;
                if (v.Rested > 0.4 || v.Rested == 0 && (e.Position - body.Position).Length > 1.2 + body.Speed * 0.2) v.Follow = true;
            }

            if (!v.Node.Visible && v.Freed is { } freed)
            {
                v.Waits += Math.Min(dt, MostStep);
                bool shown = renderer.Shows(body.From, freed);
                if (shown || v.Waits > MostWait)
                {
                    if (!shown) SwitchesForTest = SwitchesForTest with { Late = SwitchesForTest.Late + 1 };
                    v.Node.Visible = true;
                    v.Waits = 0;
                    if (v.Placed is null)
                    {
                        v.Behind = Bottom(body.From) - v.Current; // er setzt sich dort in Bewegung, wo er eben noch lag
                        v.Current += v.Behind;
                    }
                }
            }
            Shine(v, dt, ref searches);
            Place(v);
            renderer.LitChunks.Add(v.Current.ToBlockPos().Chunk);
            renderer.LitChunks.Add(body.From.Chunk);
        }
    }

    private static Vec3d Bottom(BlockPos p) => new(p.X + 0.5, p.Y, p.Z + 0.5);

    /// <summary>So weit ist er schon gekommen, zur Seite und hinunter.</summary>
    private static double Way(FallingBody body, Vec3d at)
    {
        var way = at - Bottom(body.From);
        return Math.Abs(way.X) + Math.Abs(way.Z) - way.Y;
    }

    /// <summary>Höchstens so weit auf die Stelle zu.</summary>
    private static void Fall(Visual v, Vec3d to, double far)
    {
        var way = to - v.Current;
        v.Current = way.Length <= far ? to : v.Current + way * (far / way.Length);
    }

    private void Free(int id, Visual v)
    {
        v.Node.QueueFree();
        _visuals.Remove(id);
    }

    private void Place(Visual v) => v.Node.Position = renderer.ToLocal(v.Current);

    /// <summary>
    /// Licht auf einer Seite des Blocks an dieser Stelle nach dem zuletzt gebauten Netz: wie beim liegenden das Mittel aus der Stelle davor
    /// und denen, die an sie grenzen. Null, wenn dort nichts bekannt ist (oder die Seite zugebaut ist).
    /// </summary>
    private Vector2? LightOn(BlockPos p, (int X, int Y, int Z) side)
    {
        var front = p.Offset(side.X, side.Y, side.Z);
        if (renderer.LightAt(front) is not { } middle) return null;
        var sum = new Vector2(middle.Sky, middle.Block) * 2;
        int count = 2;
        foreach (var (x, y, z) in Sides)
            if (x * side.X + y * side.Y + z * side.Z == 0 && renderer.LightAt(front.Offset(x, y, z)) is { } near)
            {
                sum += new Vector2(near.Sky, near.Block);
                count++;
            }
        return sum / count;
    }

    /// <summary>Sein Licht nachführen. Ist es dort nicht bekannt, wird es gesucht; das kostet bis zu 3 ms, also höchstens einmal je Bild.</summary>
    private void Shine(Visual v, double dt, ref int searches)
    {
        if (!v.Node.Visible) return;
        var p = (v.Current + new Vec3d(0, 0.5, 0)).ToBlockPos();
        Vector2? any = null;
        var now = new Vector2?[Sides.Length];
        for (int i = 0; i < Sides.Length; i++) any = (now[i] = LightOn(p, Sides[i])) ?? any;
        if (any is null && !v.Lit && searches++ == 0 && client.World.IsLoaded(p.X, p.Y, p.Z) && !BlockRegistry.IsOpaque(client.World.GetBlock(p)))
        {
            var (sky, block) = LightRegion.At(client.World, p.X, p.Y, p.Z);
            any = new(sky, block);
        }
        if (any is { } known) _lastLight = known;
        for (int i = 0; i < Sides.Length; i++)
            if (!v.Lit) v.Light[i] = now[i] ?? any ?? _lastLight;
            else if (now[i] is { } to) v.Light[i] = v.Light[i].Lerp(to, (float)Math.Min(1, dt * 14)); // eine zugebaute Seite sieht niemand
        v.Lit = any is not null || v.Lit;
        Vector4 Pair(int i) => new Vector4(v.Light[i].X, v.Light[i].Y, v.Light[i + 1].X, v.Light[i + 1].Y) / 15f;
        v.Node.SetInstanceShaderParameter("side_light_x", Pair(0));
        v.Node.SetInstanceShaderParameter("side_light_z", Pair(2));
        v.Node.SetInstanceShaderParameter("side_light_y", Pair(4));
    }

    /// <summary>Licht für den Staub: das hellste seiner Seiten.</summary>
    private (byte, byte) LightOf(Visual v)
    {
        var l = Vector2.Zero;
        foreach (var side in Sides)
            if (LightOn(v.Body.Cell, side) is { } light) l = l.Max(light);
        if (l == Vector2.Zero) l = _lastLight;
        return ((byte)Math.Round(l.X), (byte)Math.Round(l.Y));
    }
}
