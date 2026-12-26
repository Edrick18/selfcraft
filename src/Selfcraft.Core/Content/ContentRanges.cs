// Die Grenzen der Paketbereiche (docs/BEREICHE.md, ContentPacks). Nie verschieben, sie stecken in Spielständen.
namespace Selfcraft.Core.Items
{
    public static partial class ItemIds
    {
        /// <summary>Zweite Gegenstandsreihe: die Inhaltspakete, je <see cref="Content.ContentPacks.ItemsPerPack"/> Stück. Weit hinter den Blöcken (ab 4000) und unter 32768, weil manche Stellen Kennungen in Bits packen.</summary>
        public const ushort SecondRowFrom = 20000, SecondRowEnd = 30000;
    }
}

namespace Selfcraft.Core.World
{
    public static partial class BlockIds
    {
        /// <summary>Blöcke der Inhaltspakete, je <see cref="Content.ContentPacks.BlocksPerPack"/> Stück, hinter den Zäunen und vor der zweiten Gegenstandsreihe.</summary>
        public const ushort ContentFrom = 15000, ContentEnd = 20000;
    }
}
