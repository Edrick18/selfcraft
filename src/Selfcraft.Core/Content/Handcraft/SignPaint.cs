using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content
{
    /// <summary>An alle: Die Schrift auf diesem Schild hat diese Farbe (<see cref="WritingIds.PigmentColor"/>; 0: eingebrannt wie bisher).</summary>
    public sealed record SignPaintMsg(BlockPos Pos, byte Paint) : ContentMsg
    {
        public const byte Number = 6;
        public override ContentId Pack => ContentId.Handcraft;
        public override byte Kind => Number;
        protected override void WriteBody(BinaryWriter w) { w.Write(Pos); w.Write(Paint); }
        public static SignPaintMsg Read(BinaryReader r) => new(r.ReadBlockPos(), r.ReadByte());
    }
}

namespace Selfcraft.Core.Client
{
    public sealed partial class GameClient
    {
        private readonly Dictionary<BlockPos, byte> _signPaints = new();

        /// <summary>Schilder mit farbiger Schrift und ihr Pigment; alle anderen sind eingebrannt.</summary>
        public IReadOnlyDictionary<BlockPos, byte> SignPaints => _signPaints;

        private void ApplySignPaint(SignPaintMsg m)
        {
            if (m.Paint == 0) _signPaints.Remove(m.Pos);
            else _signPaints[m.Pos] = m.Paint;
        }
    }
}

namespace Selfcraft.Core.Server
{
    public sealed partial class GameServer
    {
        private readonly Dictionary<BlockPos, byte> _signPaints = new();

        /// <summary>
        /// Ein Schild wird beschriftet: Mit einem Pigment in der Hand bekommt die Schrift dessen Farbe (Vintage Story schreibt Schilder nur so), Holzkohle macht
        /// sie wieder dunkel. Ohne Pigment bleibt die Farbe, wie sie ist. Ab und zu geht ein Stück drauf, wie beim Wegweiser.
        /// </summary>
        private void PaintSign(PlayerSession s, BlockPos pos, string text, string old)
        {
            var held = s.Inventory.SelectedStack;
            int pigment = held.IsEmpty ? -1 : WritingIds.Pigment(held.Id), was = _signPaints.GetValueOrDefault(pos);
            int now = text.Length == 0 ? 0 : pigment < 0 ? was : pigment;
            if (now != was)
            {
                SetSignPaint(pos, (byte)now);
                if (text == old) EmitSound(Sound.MapScribble, pos.Center, 0.7f, 0.8f); // sonst klingt schon der neue Text
            }
            if (pigment < 0 || text.Length == 0 || now == was && text == old || Creative(s) || _rng.NextDouble() >= WritingIds.PigmentUsed) return;
            s.Inventory.Take(s.Inventory.Selected, 1);
            SendInventory(s);
        }

        private void SetSignPaint(BlockPos pos, byte paint)
        {
            if (paint == 0) _signPaints.Remove(pos);
            else _signPaints[pos] = paint;
            SendToAll(new SignPaintMsg(pos, paint));
        }

        private JsonArray SaveSignPaints() => new([.. _signPaints.Select(p => (JsonNode)new JsonArray(p.Key.X, p.Key.Y, p.Key.Z, (int)p.Value))]);

        private void LoadSignPaints(JsonElement data)
        {
            foreach (var row in data.EnumerateArray())
            {
                int[] n = [.. row.EnumerateArray().Select(v => v.GetInt32())];
                if (n.Length == 4 && n[3] > 0 && n[3] <= Dyes.Count) _signPaints[new BlockPos(n[0], n[1], n[2])] = (byte)n[3];
            }
        }

        /// <summary>Für Tests: die Farbe der Schrift an dieser Stelle.</summary>
        public int SignPaintForTest(BlockPos pos)
        {
            int paint = 0;
            RunOnTick(() => paint = _signPaints.GetValueOrDefault(pos));
            return paint;
        }
    }
}
