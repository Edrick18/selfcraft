using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Meshing;

namespace Selfcraft.Game.World;

/// <summary>
/// Steine, Figuren und Würfel auf einem Brett, in der Welt und groß im Fenster. Der Ursprung liegt unten in der Mitte des Blocks, Weiß sitzt bei +Z. Jeder Stein ist
/// ein eigener Knoten, darum gleitet er von Feld zu Feld; die Netze teilen sich alle Bretter.
/// </summary>
public partial class BoardView : Node3D
{
    /// <summary>So lange (Sekunden) ist ein Stein unterwegs, und so lange liegt ein geschlagener noch da, bis er abgeräumt wird.</summary>
    private const float MoveTime = 0.42f, TakenWait = 0.24f, DiceTime = 0.75f;

    private static readonly Dictionary<(TableKind, int, int, bool), ArrayMesh> Meshes = [];
    private static ArrayMesh? _die, _dot, _ring, _square, _blob;

    private sealed class Man
    {
        public required MeshInstance3D Node;
        public int Type, Side, Point;
        public Vector3 At, From, To;
        public float Clock = MoveTime, Wait;
        public float Lift;
        public MeshInstance3D? Shadow;
    }

    private readonly TableKind _kind;
    private readonly List<Man> _men = [];
    private readonly List<MeshInstance3D> _marks = [];
    private readonly MeshInstance3D[] _dice = new MeshInstance3D[2];
    private readonly Basis[] _landed = [Basis.Identity, Basis.Identity];
    private readonly Vector3[] _rest = new Vector3[2];
    private readonly StandardMaterial3D _gold, _soft, _red;
    private readonly float _seen;
    private TableMatch? _match;
    private int _steps = -1, _picked = TableHand.Nothing;
    private float _dicing = DiceTime;
    private (int Sky, int Block) _light = (15, 0);
    private float _full = -1;

    /// <param name="seen">So weit (Blöcke) sieht man die Steine; 0: immer.</param>
    public BoardView(TableKind kind, float seen)
    {
        (_kind, _seen) = (kind, seen);
        _gold = Paint(new Color(1, 0.78f, 0.28f, 0.9f));
        _soft = Paint(new Color(1, 0.85f, 0.45f, 0.3f));
        _red = Paint(new Color(0.9f, 0.16f, 0.08f, 0.5f));
    }

    private static StandardMaterial3D Paint(Color color) => new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = color, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
    };

    /// <summary>Gleitet gerade etwas?</summary>
    public bool Moving { get; private set; }

    /// <summary>Ein Stein ist auf seinem Feld angekommen (für den Klang im Fenster und den Probelauf).</summary>
    public int Landed { get; private set; }

    /// <summary>Für den Probelauf: wie viele Steine zu sehen sind.</summary>
    public int Shown => _men.Count;

    private static Vector3 Px(float x, float y, float z) => new Vector3(x - 8, y, z - 8) / 16;

    public static Vector3 SpotOf(TableKind kind, GamePiece p) => TableLayout.SpotOf(kind, p) is var (x, y, z) ? Px(x, y, z) : default;

    private MeshInstance3D Node(Mesh mesh)
    {
        var node = new MeshInstance3D { Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = _seen };
        AddChild(node);
        Lit(node, 1);
        return node;
    }

    private void Lit(MeshInstance3D node, float share)
    {
        if (_full >= 0) ItemMeshes.SetHeldLight(node, _full * share);
        else ItemMeshes.SetLight(node, (int)(_light.Sky * share), (int)(_light.Block * share));
    }

    /// <summary>Licht am Brett (0 bis 15), und wie hell die unbeleuchteten Zeichen davon sind.</summary>
    public void Light(int sky, int block, float bright)
    {
        _light = (sky, block);
        Relight(bright);
    }

    /// <summary>Im Fenster: überall gleich hell.</summary>
    public void FullLight(float bright)
    {
        _full = bright;
        Relight(1);
    }

    private void Relight(float bright)
    {
        foreach (var m in _men) Lit(m.Node, 1);
        LightDice();
        _gold.AlbedoColor = new Color(bright, 0.78f * bright, 0.28f * bright, 0.9f);
        _soft.AlbedoColor = new Color(bright, 0.85f * bright, 0.45f * bright, 0.3f);
        _red.AlbedoColor = new Color(0.9f * bright, 0.16f * bright, 0.08f * bright, 0.5f);
    }

    private ArrayMesh MeshOf(TableKind kind, int type, int side)
    {
        bool deep = _full >= 0;
        if (!Meshes.TryGetValue((kind, type, side, deep), out var mesh)) Meshes[(kind, type, side, deep)] = mesh = Build(Models.TableMesh(kind, type, side, deep));
        return mesh;
    }

    internal static ArrayMesh Build(IReadOnlyList<ModelBox> boxes)
    {
        var data = new MeshData();
        Models.Emit(data, boxes, 0, 0, 0, 1, 0);
        return Build(data);
    }

    private static ArrayMesh Build(MeshData data)
    {
        var mesh = new ArrayMesh();
        BlockMaterials.AddSurfaces(mesh, data);
        return mesh;
    }

    // ---------------- Stellung ----------------

    /// <summary>Zeigt diese Partie. Was sich bewegt hat, gleitet hinüber; beim ersten Mal steht gleich alles da.</summary>
    public void Show(TableMatch match)
    {
        bool first = _steps < 0;
        int steps = match.Game.History.Count;
        bool rolled = steps > _steps && steps > 0 && match.Game.History[^1].From == TableGame.Roll;
        if (_match == match && steps == _steps) return;
        (_match, _steps) = (match, steps);
        var left = new List<Man>(_men);
        var open = new List<GamePiece>();
        foreach (var p in match.Game.Pieces())
        {
            var same = left.Find(m => m.Point == p.Point && m.Side == p.Side && m.Type == p.Type);
            if (same is null) { open.Add(p); continue; }
            left.Remove(same);
            Send(same, p, first);
        }
        foreach (var p in open)
        {
            // derselbe Stein von einem anderen Feld, sonst einer, der sich verwandelt hat
            var goal = SpotOf(_kind, p);
            var man = left.Where(m => m.Side == p.Side).OrderBy(m => (m.Type == p.Type ? 0 : 100) + (m.Point >= TableGame.Taken == p.Point >= TableGame.Taken ? 0 : 10) + m.To.DistanceTo(goal)).FirstOrDefault();
            if (man is null)
            {
                man = new Man { Node = Node(MeshOf(_kind, p.Type, p.Side)), Side = p.Side, Type = p.Type, At = goal, From = goal, To = goal };
                man.Node.Basis = p.Side == 0 ? Basis.Identity : new Basis(Vector3.Up, Mathf.Pi);
                _men.Add(man);
            }
            else left.Remove(man);
            if (man.Type != p.Type) man.Node.Mesh = MeshOf(_kind, p.Type, p.Side);
            man.Type = p.Type;
            Send(man, p, first);
        }
        foreach (var gone in left)
        {
            gone.Node.QueueFree();
            gone.Shadow?.QueueFree();
            _men.Remove(gone);
        }
        Dice(rolled && !first);
        Mark(_picked, Hover);
        Moving = true;
    }

    private void Send(Man man, GamePiece p, bool now)
    {
        bool taken = p.Point >= TableGame.Taken && man.Point < TableGame.Taken || p.Point == BackgammonGame.Bar && _kind == TableKind.Backgammon;
        man.Point = p.Point;
        var to = SpotOf(_kind, p);
        if (to.IsEqualApprox(man.To) && !now) return;
        (man.From, man.To) = (man.At, to);
        float far = new Vector2(to.X - man.At.X, to.Z - man.At.Z).Length();
        man.Lift = Mathf.Clamp(far * 0.35f, 0.02f, 0.14f);
        (man.Clock, man.Wait) = (now ? MoveTime : 0, taken && !now ? TakenWait : 0);
        if (now) man.At = to;
        man.Node.Position = man.At;
    }

    // ---------------- Zeichen auf dem Brett ----------------

    public int Hover { get; private set; } = TableHand.Nothing;

    private static ArrayMesh Flat(float inner, float outer, int around, float turn = 0)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i < around; i++)
        {
            Vector3 At(float r, int k) => new(Mathf.Cos(turn + k * Mathf.Tau / around) * r / 16, 0, Mathf.Sin(turn + k * Mathf.Tau / around) * r / 16);
            foreach (var v in (Vector3[])[At(inner, i), At(outer, i), At(outer, i + 1), At(inner, i), At(outer, i + 1), At(inner, i + 1)]) st.AddVertex(v);
        }
        return st.Commit();
    }

    private void Put(ArrayMesh mesh, Material paint, Vector3 at, ref int used)
    {
        if (used == _marks.Count)
        {
            var node = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = _seen };
            AddChild(node);
            _marks.Add(node);
        }
        var mark = _marks[used++];
        (mark.Mesh, mark.MaterialOverride, mark.Visible) = (mesh, paint, true);
        mark.Position = at;
    }

    /// <summary>Hebt den gewählten Stein an, zeigt seine Ziele, den letzten Zug, ein Schachgebot und das Feld unter dem Fadenkreuz.</summary>
    public void Mark(int picked, int hover)
    {
        (_picked, Hover) = (picked, hover);
        if (_match is not { } match) return;
        _dot ??= Flat(0, 0.26f, 20);
        _ring ??= Flat(0.5f, 0.66f, 28);
        _square ??= Flat(0, 0.72f * Mathf.Sqrt2, 4, Mathf.Pi / 4);
        var game = match.Game;
        bool squares = _kind is TableKind.Chess or TableKind.Draughts;
        int used = 0;
        const float over = 0.045f / 16;
        var up = new Vector3(0, over, 0);
        var top = new Vector3(0, over * 1.5f, 0);
        if (game.Last is { } last && _kind != TableKind.Backgammon)
            foreach (int p in (int[])[last.From, last.To])
                if (p < (squares ? 64 : MorrisGame.Points)) Put(squares ? _square : _ring, _soft, SpotOf(_kind, new GamePiece(p, 0, 0, 0)) + up, ref used);
        if (game.InCheck && game is ChessGame && game.Pieces().FirstOrDefault(p => p.Type == ChessGame.King && p.Side == game.Turn && p.Point < 64) is { Type: ChessGame.King } king)
            Put(_square, _red, SpotOf(_kind, king) + up, ref used);
        if (picked >= 0 && !(game is MorrisGame && picked == MorrisGame.FromHand)) // beim Setzen leuchtete sonst das ganze Brett
        {
            foreach (int to in TableHand.Targets(game, picked))
            {
                var spot = TableHand.Spot(game, to, game.Turn);
                bool full = _kind != TableKind.Backgammon && game.Pieces().Any(p => p.Point == to);
                Put(full ? _ring : _dot, _gold, SpotOf(_kind, spot) + top, ref used);
            }
        }
        if (hover >= 0 && (picked >= 0 ? TableHand.Targets(game, picked).Contains(hover) : game.Legal().Any(m => m.From == hover)))
        {
            var spot = TableHand.Spot(game, hover, game.Turn);
            if (picked < 0 && _kind == TableKind.Backgammon) spot = spot with { Index = Math.Max(0, spot.Index - 1) };
            var at = SpotOf(_kind, spot);
            if (picked < 0 && _kind == TableKind.Backgammon) at.Y += TableLayout.DiscHigh / 16;
            Put(_ring, _gold, at + top, ref used);
        }
        for (int i = used; i < _marks.Count; i++) _marks[i].Visible = false;
        Moving = true; // der gewählte Stein hebt sich
    }

    // ---------------- Würfel ----------------

    /// <summary>Wie ein Würfel liegt, damit diese Zahl oben ist (Models.Die: 1 oben, 2 bei −Z, 3 bei −X).</summary>
    private static Basis FaceUp(int eyes) => eyes switch
    {
        2 => new Basis(Vector3.Right, Mathf.Pi / 2), 5 => new Basis(Vector3.Right, -Mathf.Pi / 2), 3 => new Basis(Vector3.Back, -Mathf.Pi / 2), 4 => new Basis(Vector3.Back, Mathf.Pi / 2),
        6 => new Basis(Vector3.Right, Mathf.Pi), _ => Basis.Identity,
    };

    private void Dice(bool roll)
    {
        if (_match?.Game is not BackgammonGame game) return;
        var (a, b) = game.Dice;
        for (int i = 0; i < 2; i++)
        {
            int eyes = i == 0 ? a : b;
            if (eyes == 0)
            {
                if (_dice[i] is not null) _dice[i].Visible = false;
                continue;
            }
            _dice[i] ??= Node(_die ??= Build(Models.Die()));
            _dice[i].Visible = true;
            bool right = game.History.Count <= 1 ? i == 0 : game.Thrower == 0; // zu Anfang wirft jeder einen
            float middle = right ? (TableLayout.RightFrom + TableLayout.RightEnd) / 2 : (TableLayout.Frame + TableLayout.LeftEnd) / 2;
            bool split = game.History.Count <= 1;
            if (roll || _rest[i] == default)
            {
                float wobble = (a * 7 + b * 3 + i * 5 + game.History.Count) % 10 / 10f - 0.5f;
                _rest[i] = Px(middle + (split ? wobble : (i == 0 ? -0.8f : 0.8f) + wobble * 0.5f), TableLayout.Top, 8 + wobble * 1.3f * (i == 0 ? 1 : -1));
                _landed[i] = new Basis(Vector3.Up, wobble * 2.4f + i) * FaceUp(eyes);
            }
        }
        if (roll) _dicing = 0;
        PlaceDice();
        LightDice();
    }

    private void LightDice()
    {
        if (_match?.Game is not BackgammonGame game || _dice[0] is null || _dice[1] is null) return;
        var left = game.Left.ToList();
        var (a, b) = game.Dice;
        // verbrauchte Zahlen werden dunkel; beim Pasch erst einer, dann der andere
        bool first = a == b ? left.Count > 2 : left.Contains(a), second = a == b ? left.Count > 0 : left.Contains(b);
        if (game.NeedsRoll) (first, second) = (false, false);
        Lit(_dice[0], first ? 1 : 0.5f);
        Lit(_dice[1], second ? 1 : 0.5f);
    }

    private void PlaceDice()
    {
        float t = Mathf.Clamp(_dicing / DiceTime, 0, 1), rest = 1 - t;
        for (int i = 0; i < 2; i++)
        {
            if (_dice[i] is not { Visible: true } die) continue;
            // wirft von der Seite herein, hüpft zweimal und dreht dabei aus
            float hop = Mathf.Abs(Mathf.Sin(t * Mathf.Pi * 2.5f)) * rest * rest * 0.14f;
            var spin = new Basis(new Vector3(0.8f, 0.2f, i == 0 ? 0.5f : -0.6f).Normalized(), rest * rest * 11);
            var basis = spin * _landed[i];
            var half = new Vector3(0, 0.31f / 16, 0);
            die.Transform = new Transform3D(basis, _rest[i] + new Vector3(0, hop, rest * rest * 0.16f) + half - basis * half);
        }
    }

    // ---------------- Bewegung ----------------

    public override void _Process(double delta)
    {
        if (!Moving) return;
        float d = (float)delta;
        bool busy = false;
        foreach (var m in _men)
        {
            bool held = m.Point == _picked && _match is { } match && m.Side == match.Game.Turn && IsTop(m);
            if (m.Clock < MoveTime)
            {
                if (m.Wait > 0) m.Wait -= d;
                else
                {
                    m.Clock = Math.Min(MoveTime, m.Clock + d);
                    if (m.Clock >= MoveTime) Landed++;
                }
                float t = Mathf.SmoothStep(0, 1, m.Clock / MoveTime);
                m.At = m.From.Lerp(m.To, t) + new Vector3(0, Mathf.Sin(t * Mathf.Pi) * m.Lift, 0);
                busy = true;
            }
            else m.At = m.To;
            float now = m.Node.Position.Y - m.At.Y, want = held ? 0.045f : 0;
            if (m.Clock >= MoveTime && !Mathf.IsEqualApprox(now, want, 0.0005f))
            {
                now = Mathf.MoveToward(now, want, d * 0.45f);
                busy = true;
            }
            else now = m.Clock >= MoveTime ? want : 0;
            m.Node.Position = m.At + new Vector3(0, now, 0);
            Shade(m);
        }
        if (_dicing < DiceTime)
        {
            _dicing += d;
            PlaceDice();
            busy = true;
        }
        Moving = busy;
    }

    /// <summary>Im Fenster scheint keine Sonne: Ein weicher Fleck unter dem Stein setzt ihn vom Brett ab.</summary>
    private void Shade(Man m)
    {
        if (_full < 0) return;
        if (m.Shadow is null)
        {
            m.Shadow = new MeshInstance3D { Mesh = _blob ??= Blob(), MaterialOverride = _dim, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(m.Shadow);
        }
        float wide = _kind == TableKind.Chess ? 0.62f : 0.72f;
        m.Shadow.Transform = new Transform3D(Basis.FromScale(new Vector3(wide, 1, wide)), new Vector3(m.At.X + 0.006f, m.To.Y + 0.02f / 16, m.At.Z + 0.008f));
    }

    private static readonly StandardMaterial3D _dim = new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled, RenderPriority = -1,
    };

    private static ArrayMesh Blob()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int around = 20;
        for (int i = 0; i < around; i++)
        {
            Vector3 At(float r, int k) => new(Mathf.Cos(k * Mathf.Tau / around) * r / 16, 0, Mathf.Sin(k * Mathf.Tau / around) * r / 16);
            foreach (var (v, a) in ((Vector3, float)[])[(Vector3.Zero, 0.6f), (At(0.75f, i), 0.5f), (At(0.75f, i + 1), 0.5f), (At(0.75f, i), 0.5f), (At(1.25f, i), 0), (At(1.25f, i + 1), 0), (At(0.75f, i), 0.5f), (At(1.25f, i + 1), 0), (At(0.75f, i + 1), 0.5f)])
            {
                st.SetColor(new Color(0.06f, 0.03f, 0.01f, a));
                st.AddVertex(v);
            }
        }
        return st.Commit();
    }

    /// <summary>Auf einer Spitze hebt sich nur der oberste Stein.</summary>
    private bool IsTop(Man man) => _kind != TableKind.Backgammon || _men.Where(m => m.Point == man.Point && m.Side == man.Side).MaxBy(m => m.To.Y * 100 + Math.Abs(m.To.Z) * (m.Point == BackgammonGame.Bar ? 1 : -1)) == man;
}
