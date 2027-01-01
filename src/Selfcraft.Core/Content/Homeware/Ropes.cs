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
    /// <summary>Ein Ende eines Trageseils: ein Punkt auf der Oberfläche eines Blocks, in Pixeln (0–16).</summary>
    public readonly record struct RopeEnd(BlockPos Block, byte X, byte Y, byte Z)
    {
        public Vec3d At => new(Block.X + X / 16.0, Block.Y + Y / 16.0, Block.Z + Z / 16.0);

        /// <summary>Der getroffene Punkt; dicht an der Mitte einer Fläche rastet er in ihr ein.</summary>
        public static RopeEnd Of(BlockPos block, Vec3d at)
        {
            Span<byte> p = [Px(at.X - block.X), Px(at.Y - block.Y), Px(at.Z - block.Z)];
            bool middle = true;
            foreach (byte v in p) middle &= v is 0 or 16 or >= 5 and <= 11;
            if (middle) for (int i = 0; i < 3; i++) if (p[i] is > 0 and < 16) p[i] = 8;
            return new(block, p[0], p[1], p[2]);

            static byte Px(double v) => (byte)System.Math.Clamp((int)System.Math.Round(v * 16), 0, 16);
        }

        internal void Write(BinaryWriter w) { w.Write(Block.X); w.Write(Block.Y); w.Write(Block.Z); w.Write(X); w.Write(Y); w.Write(Z); }

        internal static RopeEnd Read(BinaryReader r) => new(new BlockPos(r.ReadInt32(), r.ReadInt32(), r.ReadInt32()), Px(r), Px(r), Px(r));

        private static byte Px(BinaryReader r) => System.Math.Min(r.ReadByte(), (byte)16);
    }

    /// <summary>
    /// Ein gespanntes Trageseil (Vintage Story: supportrope): Schmuck zwischen zwei Punkten, waagerecht, senkrecht oder schräg. Es ist kein Block; man geht
    /// hindurch, und es hält nichts.
    /// </summary>
    public sealed record Rope(int Id, RopeEnd A, RopeEnd B, byte Kind)
    {
        /// <summary>Höchste Länge (Blöcke) und so viele Blöcke reicht ein Stück.</summary>
        public const double MaxLength = 16, PerPiece = 4;

        public double Length => (B.At - A.At).Length;

        public static int Cost(double length) => System.Math.Max(1, (int)System.Math.Ceiling(length / PerPiece - 1e-6));

        /// <summary>Stelle auf dem Seil, 0 bis 1: straff gespannt, lange hängen kaum merklich durch, senkrechte gar nicht.</summary>
        public static Vec3d Point(Vec3d a, Vec3d b, double t)
        {
            double flat = System.Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Z - a.Z) * (b.Z - a.Z));
            return a + (b - a) * t - new Vec3d(0, flat * 0.045 * 4 * t * (1 - t), 0);
        }

        /// <summary>Trifft der Blick das Seil? Die Entfernung, sonst null.</summary>
        public double? Hit(Vec3d eye, Vec3d look, double reach)
        {
            double wide = Meshing.Models.RopeThick(Kind) / 32 + 0.05;
            double? best = null;
            for (int i = 0; i <= 64; i++)
            {
                var to = Point(A.At, B.At, i / 64.0) - eye;
                double along = to.X * look.X + to.Y * look.Y + to.Z * look.Z;
                if (along < 0 || along > reach || best is { } b && along >= b) continue;
                if ((to - look * along).Length <= System.Math.Max(wide, Length / 128)) best = along;
            }
            return best;
        }
    }

    // ---------------- Nachrichten ----------------

    /// <summary>Vom Spieler: ein Ende hier festmachen.</summary>
    public sealed record RopeTieMsg(RopeEnd End) : ContentMsg
    {
        public const byte Number = 1;
        public override ContentId Pack => ContentId.Homeware;
        public override byte Kind => Number;
        protected override void WriteBody(BinaryWriter w) => End.Write(w);
    }

    /// <summary>Vom Spieler: dieses Seil mit dem Messer abschneiden.</summary>
    public sealed record RopeCutMsg(int Rope) : ContentMsg
    {
        public const byte Number = 2;
        public override ContentId Pack => ContentId.Homeware;
        public override byte Kind => Number;
        protected override void WriteBody(BinaryWriter w) => w.Write(Rope);
    }

    /// <summary>An alle: Dieses Seil hängt jetzt.</summary>
    public sealed record RopeMsg(Rope Rope) : ContentMsg
    {
        public const byte Number = 3;
        public override ContentId Pack => ContentId.Homeware;
        public override byte Kind => Number;
        protected override void WriteBody(BinaryWriter w) { w.Write(Rope.Id); Rope.A.Write(w); Rope.B.Write(w); w.Write(Rope.Kind); }
        public static RopeMsg Read(BinaryReader r) => new(new Rope(r.ReadInt32(), RopeEnd.Read(r), RopeEnd.Read(r), System.Math.Min(r.ReadByte(), (byte)(HomeIds.Ropes - 1))));
    }

    /// <summary>An alle: Dieses Seil ist weg.</summary>
    public sealed record RopeGoneMsg(int Rope) : ContentMsg
    {
        public const byte Number = 4;
        public override ContentId Pack => ContentId.Homeware;
        public override byte Kind => Number;
        protected override void WriteBody(BinaryWriter w) => w.Write(Rope);
    }

    /// <summary>An den Spannenden: Das erste Ende sitzt hier (null: nichts mehr in der Hand).</summary>
    public sealed record RopeStartMsg(RopeEnd? End) : ContentMsg
    {
        public const byte Number = 5;
        public override ContentId Pack => ContentId.Homeware;
        public override byte Kind => Number;
        protected override void WriteBody(BinaryWriter w) { w.Write(End is not null); End?.Write(w); }
        public static RopeStartMsg Read(BinaryReader r) => new(r.ReadBoolean() ? RopeEnd.Read(r) : null);
    }

    public sealed partial class HomePack
    {
        public override ContentMsg? ReadMessage(byte kind, BinaryReader r) => kind switch
        {
            RopeTieMsg.Number => new RopeTieMsg(RopeEnd.Read(r)),
            RopeCutMsg.Number => new RopeCutMsg(r.ReadInt32()),
            RopeMsg.Number => RopeMsg.Read(r),
            RopeGoneMsg.Number => new RopeGoneMsg(r.ReadInt32()),
            RopeStartMsg.Number => RopeStartMsg.Read(r),
            _ => null,
        };

        public override void Receive(Server.GameServer server, int player, ContentMsg msg)
        {
            if (msg is RopeTieMsg tie) server.TieRope(player, tie.End);
            else if (msg is RopeCutMsg cut) server.CutRope(player, cut.Rope);
        }

        public override void Apply(GameClient client, ContentMsg msg) => client.ApplyRopes(msg);

        public override void Tick(Server.GameServer server) => server.HomeTick();

        public override void PlayerJoined(Server.GameServer server, int player) => server.RopesJoined(player);

        public override void PlayerLeaves(Server.GameServer server, int player) => server.RopesLeft(player);

        public override JsonNode? SaveWorld(Server.GameServer server) => server.SaveRopes();

        public override void LoadWorld(Server.GameServer server, JsonElement data) => server.LoadRopes(data);
    }
}

namespace Selfcraft.Core.Client
{
    public sealed partial class GameClient
    {
        /// <summary>Alle Trageseile der Welt nach ihrer Nummer; <see cref="RopesVersion"/> wächst mit jeder Änderung.</summary>
        public Dictionary<int, Rope> Ropes { get; } = new();
        public int RopesVersion { get; private set; }

        /// <summary>Das festgemachte Ende, solange man ein Seil spannt.</summary>
        public RopeEnd? RopeStart { get; private set; }

        public void TieRope(BlockPos block, Vec3d at) => SendContent(new RopeTieMsg(RopeEnd.Of(block, at)));

        public void CutRope(int rope) => SendContent(new RopeCutMsg(rope));

        public void ApplyRopes(ContentMsg msg)
        {
            if (msg is RopeStartMsg start) { RopeStart = start.End; return; }
            if (msg is RopeMsg add) Ropes[add.Rope.Id] = add.Rope;
            else if (msg is RopeGoneMsg gone) Ropes.Remove(gone.Rope);
            RopesVersion++;
        }
    }
}

namespace Selfcraft.Core.Server
{
    public sealed partial class GameServer
    {
        private readonly Dictionary<int, Rope> _ropes = new();
        private readonly Dictionary<int, RopeEnd> _ropeStarts = new();
        private int _nextRope = 1;

        /// <summary>Erster Klick: das eine Ende, zweiter: das Seil hängt. Derselbe Punkt noch einmal gibt das Ende wieder frei.</summary>
        internal void TieRope(int player, RopeEnd end)
        {
            if (PlayerById(player) is not { Dead: false } s) return;
            var held = s.Inventory.SelectedStack;
            if (!HomeIds.IsRope(held.Id) || !InReach(s, end.Block)) return;
            if (!MayTouch(s, end.Block, ClaimRight.All, locks: false)) return; // Content/Protection
            if (!RopeHolds(_world.GetBlock(end.Block)))
            {
                Reply(s, "Hier hält ein Seil nicht.");
                return;
            }
            if (!_ropeStarts.TryGetValue(player, out var start) || !RopeHolds(_world.GetBlock(start.Block)))
            {
                _ropeStarts[player] = end;
                s.Conn.Send(new RopeStartMsg(end));
                EmitPut(held.Id, end.At);
                return;
            }
            double length = (end.At - start.At).Length;
            if (length < 0.2)
            {
                _ropeStarts.Remove(player);
                s.Conn.Send(new RopeStartMsg(null));
                return;
            }
            int cost = Rope.Cost(length), have = Enumerable.Range(0, Inventory.FirstContent).Where(i => s.Inventory[i].Id == held.Id).Sum(i => s.Inventory[i].Count);
            string? no = length > Rope.MaxLength ? $"Das ist zu weit: Ein Trageseil reicht höchstens {Rope.MaxLength:0} Blöcke."
                : RopeBlocked(start, end) is { } wall ? $"{BlockRegistry.Get(_world.GetBlock(wall)).Name} ist im Weg."
                : have < cost ? $"So weit braucht es {cost} Stück Seil."
                : _ropes.Values.Any(r => r.A == start && r.B == end || r.A == end && r.B == start) ? "Hier hängt schon ein Seil." : null;
            if (no is not null)
            {
                Reply(s, no);
                return;
            }
            for (int left = cost, i = -1; left > 0 && i < Inventory.FirstContent; i++) // erst aus der Hand, dann aus dem übrigen Gepäck
            {
                int slot = i < 0 ? s.Inventory.Selected : i;
                if (s.Inventory[slot].Id != held.Id) continue;
                int take = System.Math.Min(left, s.Inventory[slot].Count);
                s.Inventory.Take(slot, take);
                left -= take;
            }
            SendInventory(s);
            _ropeStarts.Remove(player);
            s.Conn.Send(new RopeStartMsg(null));
            var rope = new Rope(_nextRope++, start, end, (byte)(held.Id - HomeIds.Rope));
            _ropes[rope.Id] = rope;
            foreach (var p in _players.Values) p.Conn.Send(new RopeMsg(rope));
            EmitPut(held.Id, end.At);
        }

        /// <summary>Fest genug für ein Seil: alles, was kein Bewuchs, kein Wasser und kein loser Belag ist.</summary>
        private static bool RopeHolds(ushort id) => id != BlockIds.Air && BlockRegistry.Get(id) is { Replaceable: false } def && !BlockRegistry.IsLiquid(id)
            && def.Render is not (RenderKind.Plant or RenderKind.Invisible or RenderKind.Liquid or RenderKind.Pebble);

        /// <summary>Der erste volle Block dazwischen; die beiden Enden selbst zählen nicht.</summary>
        private BlockPos? RopeBlocked(RopeEnd a, RopeEnd b)
        {
            int steps = (int)System.Math.Ceiling((b.At - a.At).Length * 8);
            for (int i = 1; i < steps; i++)
            {
                var p = Rope.Point(a.At, b.At, i / (double)steps).ToBlockPos();
                if (p != a.Block && p != b.Block && BlockRegistry.IsOpaque(_world.GetBlock(p)) && i > 1 && i < steps - 1) return p;
            }
            return null;
        }

        /// <summary>Mit dem Messer abschneiden: Die Stücke kommen zurück.</summary>
        internal void CutRope(int player, int id)
        {
            if (PlayerById(player) is not { Dead: false } s || !_ropes.TryGetValue(id, out var rope)) return;
            if (ItemRegistry.Tool(s.Inventory.SelectedStack.Id)?.Kind != ToolKind.Knife) return;
            var eye = s.Position + new Vec3d(0, 1.6, 0);
            double near = Enumerable.Range(0, 33).Min(i => (Rope.Point(rope.A.At, rope.B.At, i / 32.0) - eye).Length);
            if (near > 7 || !MayTouch(s, rope.A.Block, ClaimRight.All, locks: false) || !MayTouch(s, rope.B.Block, ClaimRight.All, locks: false)) return;
            RemoveRope(rope);
            EmitSound(Sound.LineSnap, s.Position + new Vec3d(0, 1, 0));
            GiveOrDrop(s, new ItemStack((ushort)(HomeIds.Rope + rope.Kind), Rope.Cost(rope.Length)), s.Position);
        }

        private void RemoveRope(Rope rope)
        {
            _ropes.Remove(rope.Id);
            foreach (var p in _players.Values) p.Conn.Send(new RopeGoneMsg(rope.Id));
        }

        /// <summary>Verschwindet der Block an einem Ende, fällt das Seil herunter.</summary>
        private void CheckRopes(BlockPos pos, ushort id)
        {
            if (_ropes.Count == 0 || RopeHolds(id)) return;
            foreach (var rope in _ropes.Values.Where(r => r.A.Block == pos || r.B.Block == pos).ToList())
            {
                RemoveRope(rope);
                DropFromBlock(pos, new ItemStack((ushort)(HomeIds.Rope + rope.Kind), Rope.Cost(rope.Length)));
            }
        }

        internal void RopesJoined(int player)
        {
            foreach (var rope in _ropes.Values) SendContent(player, new RopeMsg(rope));
        }

        internal void RopesLeft(int player) => _ropeStarts.Remove(player);

        internal JsonNode? SaveRopes()
        {
            if (_ropes.Count == 0) return null;
            var list = new JsonArray();
            foreach (var r in _ropes.Values) list.Add(new JsonArray([.. Numbers(r.A).Concat(Numbers(r.B)).Append(r.Kind).Select(n => (JsonNode)n)]));
            return list;

            static int[] Numbers(RopeEnd e) => [e.Block.X, e.Block.Y, e.Block.Z, e.X, e.Y, e.Z];
        }

        internal void LoadRopes(JsonElement data)
        {
            if (data.ValueKind != JsonValueKind.Array) return;
            foreach (var row in data.EnumerateArray())
            {
                int[] n = [.. row.EnumerateArray().Select(v => v.GetInt32())];
                if (n.Length != 13 || n[12] is < 0 or >= HomeIds.Ropes) continue;
                RopeEnd End(int k) => new(new BlockPos(n[k], n[k + 1], n[k + 2]), (byte)n[k + 3], (byte)n[k + 4], (byte)n[k + 5]);
                _ropes[_nextRope] = new Rope(_nextRope, End(0), End(6), (byte)n[12]);
                _nextRope++;
            }
        }

        /// <summary>Für Tests und den Probelauf: alle gespannten Seile.</summary>
        public Rope[] RopesForTest
        {
            get
            {
                Rope[] all = [];
                RunOnTick(() => all = [.. _ropes.Values]);
                return all;
            }
        }
    }
}
