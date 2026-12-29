namespace Selfcraft.Core.World;

/// <summary>Blockdefinitionen der großen Holztore (31000–33495, Regeln in <see cref="BigGates"/>).</summary>
public static partial class BlockRegistry
{
    /// <summary>
    /// Wie die Holztür: aus Holz, mit jedem Werkzeug abzubauen, mit der Axt schneller. Angelblöcke brauchen Halt von unten und geben das Tor
    /// zurück; Teile geben von sich aus nichts (wer eines entfernt, nimmt das ganze Tor mit, siehe <c>GameServer.BigGates</c>).
    /// </summary>
    private static IEnumerable<BlockDef> BigGateBlocks() =>
        Enumerable.Range(BigGates.First, BigGates.End - BigGates.First).Select(i =>
        {
            ushort id = (ushort)i;
            var cell = BigGates.Decode(id);
            bool hinge = BigGates.IsHinge(id), empty = BigGates.IsEmptyCell(id);
            var size = hinge ? BigGates.SizeOf(id) : GateSize.Square;
            var box = BigGates.Box(id) is { } b ? (b.X0, b.Y0, b.Z0, b.X1, b.Y1, b.Z1) : ((byte)0, (byte)0, (byte)0, (byte)0, (byte)0, (byte)0);
            int wood = WoodVariants.Tile(TilePlanks, cell.Wood);
            string key = WoodVariants.KeyOfWood(cell.Wood);
            const string leaf = "Torflügel";
            string name = hinge ? BigGates.Name(cell.Wood, size) : cell.Wood == 0 ? leaf : $"{leaf} aus {WoodVariants.NameOfWood(cell.Wood)}";
            key = hinge
                ? BigGates.IsItem(id) ? $"{BigGates.SizeKey(size)}_{key}" : $"{BigGates.SizeKey(size)}_{key}_{(id - BigGates.First) % BigGates.PerWood % 16}"
                : $"gate_part_{key}_{(id - BigGates.First) % BigGates.PerWood - BigGates.HingeStates}";
            return new BlockDef(id, key, name, RenderKind.Model, !cell.Open, 2f, hinge ? BigGates.Item(cell.Wood, size) : BlockIds.Air, wood, wood, wood)
            {
                Interactable = true,
                Material = empty ? BlockMaterial.None : BlockMaterial.Wood, // ein leeres Feld ist auf Karte und in der Ferne nichts
                NeedsSupport = hinge,
                Box = box,
                ItemTile = hinge ? BigGates.IconTile(cell.Wood, size) : wood,
            };
        });
}
