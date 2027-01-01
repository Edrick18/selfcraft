using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content
{
    /// <summary>
    /// Ein freier Stützbalken (Vintage Story: supportbeam): ein Kantholz zwischen zwei Punkten, in jedem Winkel. Er ist kein Block, aber fest: Man stößt daran
    /// und kann darauf stehen. Die Technik mit den zwei Punkten ist die der Trageseile (<see cref="Rope"/>).
    /// </summary>
    public sealed record Beam(int Id, RopeEnd A, RopeEnd B, byte Wood)
    {
        /// <summary>Höchste Länge (Blöcke); je angefangenem Block geht ein Balken drauf.</summary>
        public const double MaxLength = 12;

        /// <summary>Halbe Dicke (Blöcke): fünf Pixel stark.</summary>
        public const double Half = 2.5 / 16;

        /// <summary>Gehobeltes, dunkles Holz mit Maserung längs.</summary>
        public static int Tile(int wood) => WoodVariants.Tile(Shelves.Tile(Shelves.TileDark), wood);

        public static int EndTile(int wood) => WoodVariants.Tile(Shelves.Tile(Shelves.TileEnd), wood);

        public double Length => (B.At - A.At).Length;

        public static int Cost(double length) => System.Math.Max(1, (int)System.Math.Ceiling(length - 0.13));

        /// <summary>
        /// Die gezeichneten Enden: Trifft der Balken schräg auf eine Fläche, steckt er ein Stück darin, sonst bliebe an der Kante ein Keil offen.
        /// </summary>
        public static (Vec3d From, Vec3d To) Ends(RopeEnd a, RopeEnd b)
        {
            var dir = (b.At - a.At).Normalized();
            return (a.At - dir * Sunk(a, dir), b.At + dir * Sunk(b, dir));

            static double Sunk(RopeEnd e, Vec3d d)
            {
                double straight = 0;
                if (e.X is 0 or 16) straight = System.Math.Max(straight, System.Math.Abs(d.X));
                if (e.Y is 0 or 16) straight = System.Math.Max(straight, System.Math.Abs(d.Y));
                if (e.Z is 0 or 16) straight = System.Math.Max(straight, System.Math.Abs(d.Z));
                return straight is 0 or > 0.995 ? 0 : // mitten im Holz eines anderen Balkens stößt er stumpf an
                    Half * System.Math.Min(1.6, System.Math.Sqrt(1 - straight * straight) / System.Math.Max(0.3, straight));
            }
        }

        /// <summary>Trifft der Blick den Balken? Die Entfernung, sonst null.</summary>
        public double? Hit(Vec3d eye, Vec3d look, double reach)
        {
            // nächster Punkt zweier Geraden, dann ein Stück zurück bis zur Oberfläche
            var d = B.At - A.At;
            var w = eye - A.At;
            double b = Dot(look, d), c = Dot(d, d), e = Dot(look, w), f = Dot(d, w), den = c - b * b;
            double t = System.Math.Clamp(den < 1e-9 ? f / c : (f - b * e) / den, 0, 1);
            var at = A.At + d * t;
            double along = Dot(at - eye, look);
            if (along < 0 || along - Half > reach || (at - (eye + look * along)).Length > Half * 1.25) return null;
            return System.Math.Max(0, along - Half);
        }

        /// <summary>Wie weit ist der Punkt von der Mitte des Balkens weg?</summary>
        public double Distance(Vec3d p)
        {
            var d = B.At - A.At;
            double t = System.Math.Clamp(Dot(p - A.At, d) / System.Math.Max(1e-9, Dot(d, d)), 0, 1);
            return (A.At + d * t - p).Length;
        }

        /// <summary>Sitzt ein Ende an diesem Punkt im oder am Holz?</summary>
        public bool Holds(Vec3d p) => Distance(p) < Half * 1.7;

        private static double Dot(Vec3d a, Vec3d b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
    }

    /// <summary>
    /// Die freien Stützbalken einer Welt als Körper: Jeder zählt als Kette kleiner Würfel, nach Blockstellen geordnet. So kann man einen flach geneigten Balken
    /// hinaufgehen und stößt an einen steilen.
    /// </summary>
    public sealed class BeamMap
    {
        private readonly Dictionary<int, Beam> _all = new();
        private readonly Dictionary<BlockPos, List<(int Id, Vec3d At)>> _cells = new();

        /// <summary>Halbe Kante der Würfel; etwas schmaler als der Balken, damit man nicht an der Luft daneben hängen bleibt.</summary>
        private const double Cube = Beam.Half * 0.92;

        /// <summary>Wächst mit jeder Änderung.</summary>
        public int Version { get; private set; }

        public int Count => _all.Count;

        public IReadOnlyCollection<Beam> All => _all.Values;

        public Beam? Get(int id) => _all.GetValueOrDefault(id);

        public void Add(Beam beam)
        {
            Remove(beam.Id);
            _all[beam.Id] = beam;
            foreach (var at in Steps(beam))
                foreach (var cell in CellsOf(at))
                {
                    if (!_cells.TryGetValue(cell, out var list)) _cells[cell] = list = [];
                    list.Add((beam.Id, at));
                }
            Version++;
        }

        public bool Remove(int id)
        {
            if (!_all.Remove(id, out var beam)) return false;
            foreach (var cell in Steps(beam).SelectMany(CellsOf).Distinct())
                if (_cells.TryGetValue(cell, out var list) && list.RemoveAll(e => e.Id == id) > 0 && list.Count == 0) _cells.Remove(cell);
            Version++;
            return true;
        }

        /// <summary>Berührt der Quader in dieser Blockstelle einen Balken?</summary>
        public bool Touches(int x, int y, int z, double minX, double minY, double minZ, double maxX, double maxY, double maxZ)
        {
            if (_cells.Count == 0 || !_cells.TryGetValue(new BlockPos(x, y, z), out var list)) return false;
            foreach (var (_, p) in list)
                if (p.X + Cube > minX && p.X - Cube < maxX && p.Y + Cube > minY && p.Y - Cube < maxY && p.Z + Cube > minZ && p.Z - Cube < maxZ) return true;
            return false;
        }

        /// <summary>Balken, an dem dieser Punkt sitzt (außer <paramref name="but"/>), sonst null.</summary>
        public Beam? At(Vec3d p, int but = 0) => _cells.TryGetValue(p.ToBlockPos(), out var list)
            ? list.Select(e => e.Id).Distinct().Where(i => i != but).Select(i => _all[i]).FirstOrDefault(b => b.Holds(p)) : null;

        private static IEnumerable<Vec3d> Steps(Beam beam)
        {
            var (from, to) = Beam.Ends(beam.A, beam.B);
            var d = to - from;
            double length = d.Length, inside = System.Math.Min(length / 2, Cube); // die Würfel enden mit dem Balken
            int steps = System.Math.Max(1, (int)System.Math.Ceiling((length - 2 * inside) / 0.12));
            for (int i = 0; i <= steps; i++) yield return from + d * ((inside + (length - 2 * inside) * i / steps) / length);
        }

        private static IEnumerable<BlockPos> CellsOf(Vec3d p)
        {
            for (int x = Floor(p.X - Cube); x <= Floor(p.X + Cube); x++)
            for (int y = Floor(p.Y - Cube); y <= Floor(p.Y + Cube); y++)
            for (int z = Floor(p.Z - Cube); z <= Floor(p.Z + Cube); z++)
                yield return new BlockPos(x, y, z);

            static int Floor(double v) => (int)System.Math.Floor(v);
        }
    }

    // ---------------- Nachrichten ----------------

    /// <summary>Vom Spieler: ein Ende hier ansetzen.</summary>
    public sealed record BeamSetMsg(RopeEnd End) : ContentMsg
    {
        public const byte Number = 1;
        public override ContentId Pack => ContentId.Handcraft;
        public override byte Kind => Number;
        protected override void WriteBody(BinaryWriter w) => End.Write(w);
    }

    /// <summary>Vom Spieler: diesen Balken mit der Brechstange abnehmen.</summary>
    public sealed record BeamPryMsg(int Beam) : ContentMsg
    {
        public const byte Number = 2;
        public override ContentId Pack => ContentId.Handcraft;
        public override byte Kind => Number;
        protected override void WriteBody(BinaryWriter w) => w.Write(Beam);
    }

    /// <summary>An alle: Dieser Balken steht jetzt.</summary>
    public sealed record BeamMsg(Beam Beam) : ContentMsg
    {
        public const byte Number = 3;
        public override ContentId Pack => ContentId.Handcraft;
        public override byte Kind => Number;
        protected override void WriteBody(BinaryWriter w) { w.Write(Beam.Id); Beam.A.Write(w); Beam.B.Write(w); w.Write(Beam.Wood); }
        public static BeamMsg Read(BinaryReader r) => new(new Beam(r.ReadInt32(), RopeEnd.Read(r), RopeEnd.Read(r), System.Math.Min(r.ReadByte(), (byte)(HandIds.Woods - 1))));
    }

    /// <summary>An alle: Dieser Balken ist weg.</summary>
    public sealed record BeamGoneMsg(int Beam) : ContentMsg
    {
        public const byte Number = 4;
        public override ContentId Pack => ContentId.Handcraft;
        public override byte Kind => Number;
        protected override void WriteBody(BinaryWriter w) => w.Write(Beam);
    }

    /// <summary>An den Bauenden: Das erste Ende sitzt hier (null: nichts mehr angesetzt).</summary>
    public sealed record BeamStartMsg(RopeEnd? End) : ContentMsg
    {
        public const byte Number = 5;
        public override ContentId Pack => ContentId.Handcraft;
        public override byte Kind => Number;
        protected override void WriteBody(BinaryWriter w) { w.Write(End is not null); End?.Write(w); }
        public static BeamStartMsg Read(BinaryReader r) => new(r.ReadBoolean() ? RopeEnd.Read(r) : null);
    }

    public sealed partial class HandcraftPack
    {
        public override ContentMsg? ReadMessage(byte kind, BinaryReader r) => kind switch
        {
            BeamSetMsg.Number => new BeamSetMsg(RopeEnd.Read(r)),
            BeamPryMsg.Number => new BeamPryMsg(r.ReadInt32()),
            BeamMsg.Number => BeamMsg.Read(r),
            BeamGoneMsg.Number => new BeamGoneMsg(r.ReadInt32()),
            BeamStartMsg.Number => BeamStartMsg.Read(r),
            SignPaintMsg.Number => SignPaintMsg.Read(r),
            _ => null,
        };

        public override void Receive(Server.GameServer server, int player, ContentMsg msg)
        {
            if (msg is BeamSetMsg set) server.SetBeam(player, set.End);
            else if (msg is BeamPryMsg pry) server.PryBeam(player, pry.Beam);
        }

        public override void Apply(GameClient client, ContentMsg msg) => client.ApplyBeams(msg);

        public override void PlayerJoined(Server.GameServer server, int player) => server.BeamsJoined(player);

        public override void PlayerLeaves(Server.GameServer server, int player) => server.BeamsLeft(player);

        public override JsonNode? SaveWorld(Server.GameServer server) => server.SaveFreeBeams();

        public override void LoadWorld(Server.GameServer server, JsonElement data) => server.LoadFreeBeams(data);
    }
}

namespace Selfcraft.Core.Client
{
    public sealed partial class GameClient
    {
        /// <summary>Das angesetzte Ende, solange man einen freien Stützbalken setzt. Die Balken selbst stehen in der Welt (<see cref="ChunkMap.Beams"/>).</summary>
        public RopeEnd? BeamStart { get; private set; }

        public void SetBeam(BlockPos block, Vec3d at) => SendContent(new BeamSetMsg(RopeEnd.Of(block, at)));

        public void PryBeam(int beam) => SendContent(new BeamPryMsg(beam));

        public void ApplyBeams(ContentMsg msg)
        {
            if (msg is SignPaintMsg paint) ApplySignPaint(paint);
            else if (msg is BeamStartMsg start) BeamStart = start.End;
            else if (msg is BeamMsg add) World.Beams.Add(add.Beam);
            else if (msg is BeamGoneMsg gone) World.Beams.Remove(gone.Beam);
        }
    }
}

namespace Selfcraft.Core.Server
{
    public sealed partial class GameServer
    {
        private readonly Dictionary<int, RopeEnd> _beamStarts = new();
        private int _nextBeam = 1;

        /// <summary>Hält hier ein Balkenende: an einem festen Block oder an einem anderen Balken?</summary>
        private bool BeamHolds(RopeEnd end, int but = 0) => RopeHolds(_world.GetBlock(end.Block)) || _world.Beams.At(end.At, but) is not null;

        /// <summary>Erster Klick: das eine Ende, zweiter: der Balken steht. Derselbe Punkt noch einmal nimmt das Ende wieder weg.</summary>
        internal void SetBeam(int player, RopeEnd end)
        {
            if (PlayerById(player) is not { Dead: false } s) return;
            var held = s.Inventory.SelectedStack;
            if (!HandIds.IsBeamItem(held.Id) || !InReach(s, end.Block)) return;
            if (!MayTouch(s, end.Block, ClaimRight.All, locks: false)) return; // Content/Protection
            if (!BeamHolds(end))
            {
                Reply(s, "Hier hält ein Balken nicht.");
                return;
            }
            if (!_beamStarts.TryGetValue(player, out var start) || !BeamHolds(start))
            {
                _beamStarts[player] = end;
                s.Conn.Send(new BeamStartMsg(end));
                EmitPut(held.Id, end.At);
                return;
            }
            double length = (end.At - start.At).Length;
            if (length < 0.3)
            {
                _beamStarts.Remove(player);
                s.Conn.Send(new BeamStartMsg(null));
                return;
            }
            var beam = new Beam(_nextBeam, start, end, (byte)(held.Id - HandIds.BeamItem));
            int cost = Beam.Cost(length), have = Enumerable.Range(0, Inventory.FirstContent).Where(i => s.Inventory[i].Id == held.Id).Sum(i => s.Inventory[i].Count);
            string? no = length > Beam.MaxLength ? $"Das ist zu weit: Ein Stützbalken reicht höchstens {Beam.MaxLength:0} Blöcke."
                : BeamBlocked(start, end) is { } wall ? $"{BlockRegistry.Get(_world.GetBlock(wall)).Name} ist im Weg."
                : have < cost && !Creative(s) ? $"So weit braucht es {cost} Stützbalken."
                : _world.Beams.All.Any(r => r.A == start && r.B == end || r.A == end && r.B == start) ? "Hier steht schon ein Balken."
                : BeamHitsSomeone(beam) ? "Da steht jemand im Weg." : null;
            if (no is not null)
            {
                Reply(s, no);
                return;
            }
            if (!Creative(s))
                for (int left = cost, i = -1; left > 0 && i < Inventory.FirstContent; i++) // erst aus der Hand, dann aus dem übrigen Gepäck
                {
                    int slot = i < 0 ? s.Inventory.Selected : i;
                    if (s.Inventory[slot].Id != held.Id) continue;
                    int take = System.Math.Min(left, s.Inventory[slot].Count);
                    s.Inventory.Take(slot, take);
                    left -= take;
                }
            SendInventory(s);
            _beamStarts.Remove(player);
            s.Conn.Send(new BeamStartMsg(null));
            _nextBeam++;
            _world.Beams.Add(beam);
            foreach (var p in _players.Values) p.Conn.Send(new BeamMsg(beam));
            EmitPlaced(end.Block, held.Id);
        }

        /// <summary>Der erste volle Block dazwischen; an den Enden darf der Balken anliegen.</summary>
        private BlockPos? BeamBlocked(RopeEnd a, RopeEnd b)
        {
            int steps = (int)System.Math.Ceiling((b.At - a.At).Length * 8);
            for (int i = 2; i < steps - 1; i++)
            {
                var p = (a.At + (b.At - a.At) * (i / (double)steps)).ToBlockPos();
                if (p != a.Block && p != b.Block && BlockRegistry.IsOpaque(_world.GetBlock(p))) return p;
            }
            return null;
        }

        private bool BeamHitsSomeone(Beam beam)
        {
            var alone = new BeamMap();
            alone.Add(beam);
            const double half = Physics.PlayerBody.HalfWidth;
            foreach (var s in _players.Values)
            {
                var p = s.Position;
                for (int x = (int)System.Math.Floor(p.X - half); x <= (int)System.Math.Floor(p.X + half); x++)
                for (int y = (int)System.Math.Floor(p.Y); y <= (int)System.Math.Floor(p.Y + Physics.PlayerBody.Height); y++)
                for (int z = (int)System.Math.Floor(p.Z - half); z <= (int)System.Math.Floor(p.Z + half); z++)
                    if (alone.Touches(x, y, z, p.X - half, p.Y, p.Z - half, p.X + half, p.Y + Physics.PlayerBody.Height, p.Z + half)) return true;
            }
            return false;
        }

        /// <summary>Mit der Brechstange abnehmen: Die Balken kommen heil zurück.</summary>
        internal void PryBeam(int player, int id)
        {
            if (PlayerById(player) is not { Dead: false } s || _world.Beams.Get(id) is not { } beam || !Crowbars.Is(s.Inventory.SelectedStack.Id)) return;
            if (beam.Distance(s.Position + new Vec3d(0, 1.6, 0)) > 7) return;
            if (!MayTouch(s, beam.A.Block, ClaimRight.All, locks: false) || !MayTouch(s, beam.B.Block, ClaimRight.All, locks: false)) return;
            RemoveBeam(beam);
            EmitSound(Sound.BreakWood, beam.A.At + (beam.B.At - beam.A.At) * 0.5, 0.8f, 1.15f);
            if (!Creative(s)) GiveOrDrop(s, BeamStack(beam), s.Position, send: false);
            WearSelected(s);
            SendInventory(s);
            DropLooseBeams();
        }

        private static ItemStack BeamStack(Beam beam) => new((ushort)(HandIds.BeamItem + beam.Wood), Beam.Cost(beam.Length));

        private void RemoveBeam(Beam beam)
        {
            _world.Beams.Remove(beam.Id);
            foreach (var p in _players.Values) p.Conn.Send(new BeamGoneMsg(beam.Id));
        }

        /// <summary>Verschwindet, woran ein Ende sitzt, kommt der Balken herunter, und mit ihm, was an ihm hing. Aus <see cref="BroadcastBlock"/>.</summary>
        private void HandcraftBlockChanged(BlockPos pos, ushort id)
        {
            if (_signPaints.ContainsKey(pos) && !Signs.IsWritable(id)) SetSignPaint(pos, 0);
            if (_world.Beams.Count == 0 || RopeHolds(id) || !_world.Beams.All.Any(b => b.A.Block == pos || b.B.Block == pos)) return;
            DropLooseBeams();
        }

        private void DropLooseBeams()
        {
            // Fest ist, wessen beide Enden an einem Block oder an einem festen Balken sitzen; zwei, die nur noch aneinander lehnen, fallen
            var loosened = _world.Beams.All.ToList();
            var firm = new List<Beam>();
            bool Held(RopeEnd end) => !_world.IsLoaded(end.Block.X, end.Block.Y, end.Block.Z) || RopeHolds(_world.GetBlock(end.Block)) || firm.Any(f => f.Holds(end.At));
            while (loosened.FirstOrDefault(b => Held(b.A) && Held(b.B)) is { } next)
            {
                firm.Add(next);
                loosened.Remove(next);
            }
            foreach (var loose in loosened)
            {
                RemoveBeam(loose);
                DropFromBlock((loose.A.At + (loose.B.At - loose.A.At) * 0.5).ToBlockPos(), BeamStack(loose));
            }
        }

        internal void BeamsJoined(int player)
        {
            foreach (var beam in _world.Beams.All) SendContent(player, new BeamMsg(beam));
            foreach (var (pos, paint) in _signPaints) SendContent(player, new SignPaintMsg(pos, paint));
        }

        internal void BeamsLeft(int player) => _beamStarts.Remove(player);

        internal JsonNode? SaveFreeBeams()
        {
            if (_world.Beams.Count == 0 && _signPaints.Count == 0) return null;
            var list = new JsonArray();
            foreach (var b in _world.Beams.All) list.Add(new JsonArray([.. Numbers(b.A).Concat(Numbers(b.B)).Append(b.Wood).Select(n => (JsonNode)n)]));
            return new JsonObject { ["beams"] = list, ["signs"] = SaveSignPaints() };

            static int[] Numbers(RopeEnd e) => [e.Block.X, e.Block.Y, e.Block.Z, e.X, e.Y, e.Z];
        }

        internal void LoadFreeBeams(JsonElement data)
        {
            if (data.ValueKind != JsonValueKind.Object) return;
            if (data.TryGetProperty("signs", out var signs)) LoadSignPaints(signs);
            if (!data.TryGetProperty("beams", out var beams)) return;
            foreach (var row in beams.EnumerateArray())
            {
                int[] n = [.. row.EnumerateArray().Select(v => v.GetInt32())];
                if (n.Length != 13 || n[12] is < 0 or >= HandIds.Woods) continue;
                RopeEnd End(int k) => new(new BlockPos(n[k], n[k + 1], n[k + 2]), (byte)n[k + 3], (byte)n[k + 4], (byte)n[k + 5]);
                _world.Beams.Add(new Beam(_nextBeam++, End(0), End(6), (byte)n[12]));
            }
        }

        /// <summary>Für Tests und den Probelauf: alle freien Stützbalken.</summary>
        public Beam[] BeamsForTest
        {
            get
            {
                Beam[] all = [];
                RunOnTick(() => all = [.. _world.Beams.All]);
                return all;
            }
        }
    }
}
