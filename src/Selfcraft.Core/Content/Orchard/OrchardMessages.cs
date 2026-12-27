using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Orchard;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Content.Orchard
{
    /// <summary>Spiel → Server: den Steckling in der Hand an diese Fläche setzen (auf die Erde) oder auf den Ast pfropfen. <c>Face</c>: 0 oben, 1 +x, 2 −x, 3 +z, 4 −z.</summary>
    public sealed record OrchardPlantMsg(BlockPos Pos, byte Face) : ContentMsg
    {
        public const byte Number = 0;
        public override ContentId Pack => ContentId.Orchard;
        public override byte Kind => Number;

        protected override void WriteBody(BinaryWriter w)
        {
            w.Write(Pos);
            w.Write(Face);
        }

        public static OrchardPlantMsg Read(BinaryReader r) => new(r.ReadBlockPos(), r.ReadByte());

        public static (int X, int Y, int Z) Step(byte face) => face switch { 1 => (1, 0, 0), 2 => (-1, 0, 0), 3 => (0, 0, 1), 4 => (0, 0, -1), _ => (0, 1, 0) };
    }

    /// <summary>Spiel → Server: Wie geht es dem Baum an dieser Stelle?</summary>
    public sealed record OrchardAskMsg(BlockPos Pos) : ContentMsg
    {
        public const byte Number = 1;
        public override ContentId Pack => ContentId.Orchard;
        public override byte Kind => Number;

        protected override void WriteBody(BinaryWriter w) => w.Write(Pos);

        public static OrchardAskMsg Read(BinaryReader r) => new(r.ReadBlockPos());
    }

    [Flags]
    public enum OrchardFlags : byte { None = 0, Planted = 1, Rooting = 2, Graft = 4, Young = 8 }

    /// <summary>
    /// Server → Spiel: der Ast an dieser Stelle: Sorte, Stufe, Spielstunden bis zur nächsten, gesammelte und nötige Kälte.
    /// </summary>
    public sealed record OrchardInfoMsg(BlockPos Pos, FruitKind Variety, FruitStage Stage, float Hours, float Chill, float Need, OrchardFlags Flags) : ContentMsg
    {
        public const byte Number = 2;
        public override ContentId Pack => ContentId.Orchard;
        public override byte Kind => Number;

        protected override void WriteBody(BinaryWriter w)
        {
            w.Write(Pos);
            w.Write((byte)Variety);
            w.Write((byte)Stage);
            w.Write(Hours);
            w.Write(Chill);
            w.Write(Need);
            w.Write((byte)Flags);
        }

        public static OrchardInfoMsg Read(BinaryReader r) =>
            new(r.ReadBlockPos(), (FruitKind)r.ReadByte(), (FruitStage)r.ReadByte(), r.ReadFiniteSingle(), r.ReadFiniteSingle(), r.ReadFiniteSingle(), (OrchardFlags)r.ReadByte());

        /// <summary>Was das Spiel beim Ansehen sagt.</summary>
        public string Text
        {
            get
            {
                var v = FruitTrees.Of(Variety);
                int days = System.Math.Max(1, (int)System.Math.Ceiling(Hours / 24));
                if (Flags.HasFlag(OrchardFlags.Rooting))
                    return Flags.HasFlag(OrchardFlags.Graft) ? $"Edelreis vom {v.Tree}: wächst gerade an, noch rund {days} Tage" : $"{v.Cutting}: schlägt gerade Wurzeln, noch rund {days} Tage";
                return Stage switch
                {
                    FruitStage.Dead => $"{v.Tree}: erfroren",
                    FruitStage.Dormant => $"{v.Tree}: Winterruhe, Kälte {(int)Chill} von {(int)Need} Stunden",
                    FruitStage.Blossom => $"{v.Tree} in Blüte, noch rund {days} Tage",
                    FruitStage.Unripe => $"{v.Tree} mit jungen Früchten, reif in rund {days} Tagen",
                    FruitStage.Ripe => $"{v.Tree}: reife Früchte",
                    _ => Flags.HasFlag(OrchardFlags.Young) ? $"{v.Tree}: noch jung, er wächst" : $"{v.Tree}: ohne Früchte",
                };
            }
        }
    }
}

namespace Selfcraft.Core.Client
{
    public sealed partial class GameClient
    {
        /// <summary>Der zuletzt erfragte Obstbaum.</summary>
        public OrchardInfoMsg? OrchardInfo { get; private set; }

        internal void ApplyOrchard(ContentMsg msg)
        {
            if (msg is OrchardInfoMsg info) OrchardInfo = info;
        }
    }
}
