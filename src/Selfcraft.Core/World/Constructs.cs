using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>Konstruktionsblock (<see cref="Constructs"/>): der offene Rahmen, gleich hinter den Strom-Teilen.</summary>
    public const ushort Construct = ElectricEnd;
}

/// <summary>Welt, die weiß, wo ein Konstruktionsblock steckt und welches Kabel darin liegt.</summary>
public interface IInlayAccess
{
    /// <summary>Eintrag an der Stelle (siehe <see cref="Constructs"/>), 0 = keiner.</summary>
    byte InlayAt(BlockPos p);
}

/// <summary>
/// Konstruktionsblock (Vorgabe des Nutzers): ein Rahmen, den man meißeln kann, in den ein Kabel kommt und dann ein Block, der angezeigt
/// wird und dessen Eigenschaften gelten, damit Keller und Räume damit gehen.
///
/// <para>Der offene Rahmen ist der Block <see cref="BlockIds.Construct"/>. Wird er verkleidet, steht an seiner Stelle wirklich der eingesetzte
/// Block (oder dessen gemeißelte Fassung, wenn der Rahmen schon eine Form hat): Härte, Werkzeug, Licht, Klang, Raum und Keller stimmen
/// dadurch von selbst. Dass ein Rahmen dahintersteckt und welches Kabel darin liegt, merkt sich der Chunk als Eintrag
/// (<see cref="Chunk.InlayAt"/>). Der Eintrag bleibt, solange dort ein Rahmen oder eine Verkleidung steht (<see cref="Keeps"/>).</para>
///
/// <para>Ein Kabel im Rahmen leitet wie eine Durchführung nach allen sechs Seiten, mit Verlust und Durchsatz seiner Art. Für das Netz und das
/// Bild gibt <see cref="Electrics.At"/> dafür eine eigene Kennung zurück, die es als Block nicht gibt (<see cref="InWall"/>).</para>
/// </summary>
public static class Constructs
{
    // ---------------- Eintrag im Chunk ----------------

    /// <summary>Eintrag: ein Rahmen ohne Kabel. Mit Kabel der Art k: <c>Empty + 1 + k</c>.</summary>
    public const byte Empty = 1;

    public static byte With(CableKind? cable) => cable is null ? Empty : (byte)(Empty + 1 + cable.Index);

    /// <summary>Das Kabel zu einem Eintrag, null = keins.</summary>
    public static CableKind? CableOf(byte inlay) => inlay > Empty && inlay - Empty <= Cables.Kinds.Length ? Cables.Kinds[inlay - Empty - 1] : null;

    public static bool IsInlay(byte inlay) => inlay <= Empty + Cables.Kinds.Length;

    /// <summary>Das Kabel im Rahmen an dieser Stelle, null = keins (oder kein Rahmen).</summary>
    public static CableKind? CableAt(IBlockAccess world, BlockPos p) => world is IInlayAccess inlays ? CableOf(inlays.InlayAt(p)) : null;

    /// <summary>Steckt hier ein Rahmen hinter einer Verkleidung?</summary>
    public static bool Covered(IBlockAccess world, BlockPos p, ushort id) => id != BlockIds.Construct && world is IInlayAccess inlays && inlays.InlayAt(p) != 0;

    // ---------------- Verkleiden ----------------

    private static bool[]? _covers;

    /// <summary>
    /// Lässt sich der Block einsetzen? Alles, was einen Raum schließt und sonst nichts tut: volle Blöcke aus Stein, Erde, Holz oder Ziegel,
    /// keine Behälter, Maschinen, Öfen und Türen.
    /// </summary>
    public static bool CanCover(ushort block)
    {
        var covers = _covers ??= [.. Enumerable.Range(0, BlockRegistry.Count).Select(i => IsCover((ushort)i))];
        return block < covers.Length && covers[block];
    }

    private static bool IsCover(ushort id)
    {
        if (!BlockRegistry.Exists(id)) return false;
        var def = BlockRegistry.Get(id);
        return def.Render == RenderKind.Opaque && def.Solid && def.Breakable && !def.Interactable && !def.NeedsSupport && !def.Replaceable
               && def.LightEmission == 0 && def.Material is BlockMaterial.Stone or BlockMaterial.Soil or BlockMaterial.Wood && !Electrics.Is(id)
               && !Facings.Has(id) && !PowerNet.BackDriven(id) && !Mechanics.IsMechanical(id) && !BlockRegistry.IsStorageNode(id)
               && ContainerRules.KindOf(id) == ContainerKind.None && !BlockIds.IsIce(id) && !Masonry.IsTimber(id); // Fachwerk ist mehr als eine Kachel
    }

    /// <summary>
    /// Der Block, der im Rahmen steht, wenn dieser Gegenstand eingesetzt wird; 0, wenn er nicht passt. In einen Rahmen, der schon gemeißelt
    /// ist, passt nur, was sich meißeln lässt: Er übernimmt dann die Form.
    /// </summary>
    public static ushort CoverFor(ushort item, bool shaped) => !CanCover(item) ? (ushort)0 : shaped ? Chiseled.Of(item) : Trees.Placed(item);

    /// <summary>Kann dieser Gegenstand in einen offenen Rahmen (Kabel oder Verkleidung)?</summary>
    public static bool Fits(ushort item) => Cables.Is(item) || CanCover(item);

    /// <summary>Bleibt der Rahmen erhalten, wenn hier dieser Block steht? Offen, verkleidet oder gemeißelt verkleidet, sonst ist er weg.</summary>
    public static bool Keeps(ushort block) => block == BlockIds.Construct || Chiseled.Is(block) || CanCover(block);

    // ---------------- Kabel im Netz ----------------

    /// <summary>Erste der Kennungen für Kabel im Rahmen: je Art eine, dahinter je eine für „vom Schalter getrennt“. Kein Block hat sie.</summary>
    private const ushort InWallFrom = 0xFFF0;

    public static ushort InWall(CableKind cable, bool cut = false) => (ushort)(InWallFrom + cable.Index + (cut ? Cables.Kinds.Length : 0));

    public static bool IsInWall(ushort id) => id >= InWallFrom && id < InWallFrom + 2 * Cables.Kinds.Length;

    public static CableKind InWallKind(ushort id) => Cables.Kinds[(id - InWallFrom) % Cables.Kinds.Length];

    /// <summary>Unterbricht ein Schalter diese Leitung?</summary>
    public static bool IsCut(ushort id) => IsInWall(id) && id - InWallFrom >= Cables.Kinds.Length;

    /// <summary>
    /// Ein Stromschalter an der Wand schaltet das Kabel in der Wand dahinter: Steht er auf „aus“, geht hier nichts hindurch, wie bei einem
    /// Lichtschalter im Haus.
    /// </summary>
    public static bool SwitchedOff(IBlockAccess world, BlockPos p)
    {
        for (int f = 0; f < 4; f++)
        {
            var n = PowerNet.Step(p, PowerNet.Opposite(PowerNet.FacingDir(f)));
            ushort id = world.GetBlock(n.X, n.Y, n.Z);
            if (Electrics.PartOf(id) == ElectricPart.Switch && Facings.Of(id) == f && !Electrics.IsOn(id)) return true;
        }
        return false;
    }

    // ---------------- Bild ----------------

    /// <summary>So dick sind die Balken des offenen Rahmens (Würfel).</summary>
    public const int Beam = 2;

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<byte[], byte[]> Frames = new();
    private static readonly byte[] FullFrame = Lattice(Chiseled.Full());

    /// <summary>
    /// Die Balken des offenen Rahmens zu einer Form (null = voller Block): Jede Kante der Form ist ein Balken, dazwischen ist er offen. So
    /// sieht man das Kabel darin, und beim Meißeln wandern die Kanten mit. Nur für das Bild; gehen, zielen und meißeln richtet sich nach der Form.
    /// </summary>
    public static byte[] FrameShape(byte[]? bits)
    {
        if (bits is null) return FullFrame;
        return Frames.GetValue(bits, Lattice);
    }

    private static byte[] Lattice(byte[] bits)
    {
        const int s = Chiseled.Size;
        var beams = new byte[Chiseled.Bytes];
        bool Filled(int x, int y, int z) => (uint)x < s && (uint)y < s && (uint)z < s && Chiseled.Get(bits, x, y, z);
        for (int y = 0; y < s; y++)
        for (int z = 0; z < s; z++)
        for (int x = 0; x < s; x++)
        {
            if (!Chiseled.Get(bits, x, y, z)) continue;
            bool nx = false, ny = false, nz = false;
            for (int k = 1; k <= Beam; k++)
            {
                nx |= !Filled(x + k, y, z) || !Filled(x - k, y, z);
                ny |= !Filled(x, y + k, z) || !Filled(x, y - k, z);
                nz |= !Filled(x, y, z + k) || !Filled(x, y, z - k);
            }
            if ((nx ? 1 : 0) + (ny ? 1 : 0) + (nz ? 1 : 0) < 2) continue;
            int i = Chiseled.Index(x, y, z);
            beams[i >> 3] |= (byte)(1 << (i & 7));
        }
        return beams;
    }
}
