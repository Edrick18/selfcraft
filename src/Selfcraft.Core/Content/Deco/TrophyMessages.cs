using System.Collections.Generic;
using System.IO;
using Selfcraft.Core.Content;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Content
{
    /// <summary>Welche Galionsfigur ein Boot trägt (Server → Spiel).</summary>
    public sealed record FigureheadMsg(int Entity, ushort Item) : ContentMsg
    {
        public const byte Number = 1;
        public override ContentId Pack => ContentId.Deco;
        public override byte Kind => Number;

        protected override void WriteBody(BinaryWriter w)
        {
            w.Write(Entity);
            w.Write(Item);
        }

        public static FigureheadMsg Read(BinaryReader r) => new(r.ReadInt32(), r.ReadUInt16());
    }
}

namespace Selfcraft.Core.Client
{
    public sealed partial class GameClient
    {
        /// <summary>Je Boot die Galionsfigur, wenn es eine trägt (Paket Bauen und Deko).</summary>
        public Dictionary<int, ushort> Figureheads { get; } = new();
    }
}
