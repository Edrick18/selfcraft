using Selfcraft.Core.Gen;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Bauen und Einrichten, Gruppe „Baustoffe“ (<see cref="Masonry"/>). Quader, polierter Stein und Putz sind gewöhnliche Würfel. Fachwerk ist auch ein voller Block, aber jede
/// sichtbare Seite ist gebaut: Balken bündig mit der Wand, das Gefach einen Pixel zurück, Streben dazwischen.
/// </summary>
public static partial class Models
{
    /// <summary>Breite eines Balkens (Pixel). Steht Fachwerk neben Fachwerk, teilen sich beide Blöcke einen Balken: jeder zeichnet die Hälfte.</summary>
    public const float TimberWidth = 3;

    /// <summary>Form eines Blocks der Gruppe; null nimmt den Notbehelf.</summary>
    private static IReadOnlyList<ModelBox>? MasonryBlock(ushort id) => null;

    /// <summary>Form in der Hand, am Boden und im Fach, wenn sie anders ist als der Block.</summary>
    private static IReadOnlyList<ModelBox>? MasonryItem(ushort id)
    {
        if (!Masonry.IsTimber(id)) return null;
        var list = new List<ModelBox>();
        foreach (var f in Faces) TimberSide(list, id, f.Nx, f.Ny, f.Nz, null, 0, 0, 0);
        return list;
    }

    /// <summary>
    /// Eine Seite eines Fachwerkblocks, nur was von außen zu sehen ist. <paramref name="near"/> liest die Nachbarn (null: allein stehend, wie in der Hand); (wx, wy, wz) ist die
    /// Stelle in der Welt, nach ihr wechseln Maserung und Putz. Ein Balken auf der Blockgrenze bekommt von beiden Seiten dieselbe Maserung.
    /// </summary>
    public static void TimberSide(List<ModelBox> to, ushort id, int nx, int ny, int nz, Func<int, int, int, ushort>? near, int wx, int wy, int wz)
    {
        bool Joins(int dx, int dy, int dz) => near is not null && Masonry.IsTimber(near(dx, dy, dz)) && !BlockRegistry.Hides(near(dx + nx, dy + ny, dz + nz));
        if (ny != 0)
        {
            // oben und unten liegen die Balken längs der Wand
            bool alongZ = (Joins(0, 0, 1) || Joins(0, 0, -1)) && !Joins(1, 0, 0) && !Joins(-1, 0, 0);
            to.Add(new ModelBox(0, 0, 0, 16, 16, 16, Masonry.TileOf(Masonry.TileTimberTop), Hide: 0x3f & ~(ny > 0 ? 1 : 2), Grain: alongZ ? 2 : 0));
            return;
        }

        bool onZ = nz != 0;                                   // die Seite liegt quer zu Z, ihre waagerechte Achse ist X
        int ax = onZ ? 1 : 0, az = onZ ? 0 : 1, along = onZ ? wx : wz, plane = (onZ ? wz : wx) * 4 + nx + nz + (onZ ? 2 : 0);
        const float full = TimberWidth, half = TimberWidth / 2, row = 6f / TextureAtlas.TileSize, texel = 1f / TextureAtlas.TileSize;
        float left = Joins(-ax, 0, -az) ? half : full, right = Joins(ax, 0, az) ? half : full, low = Joins(0, -1, 0) ? half : full, high = Joins(0, 1, 0) ? half : full;

        const int up = 1, down = 2;
        int before = onZ ? 16 : 4, after = onZ ? 32 : 8, front = onZ ? nz > 0 ? 8 : 4 : nx > 0 ? 32 : 16;
        // Quader auf der Seite: a waagerecht, b senkrecht, von der Tiefe d0 bis d1 hinter der Blockseite; turn dreht ihn um die Mitte der Seite (steigt nach +a an)
        void Put(float a0, float b0, float a1, float b1, float d0, float d1, int tile, int show, int grain = -1, float du = 0, float dv = 0, float turn = 0)
        {
            float near0 = nx + nz > 0 ? 16 - d1 : d0, near1 = nx + nz > 0 ? 16 - d0 : d1;
            int hide = 0x3f & ~(front | show);
            to.Add(onZ
                ? new ModelBox(a0, b0, near0, a1, b1, near1, tile, RotZ: turn, Ox: 8, Oy: 8, Oz: 8, Hide: hide, Grain: grain, Du: du, Dv: dv)
                : new ModelBox(near0, b0, a0, near1, b1, a1, tile, RotX: -turn, Ox: 8, Oy: 8, Oz: 8, Hide: hide, Grain: grain == 0 ? 2 : grain, Du: du, Dv: dv));
        }
        // Balken in der Kachel und ihre Abwandlung: waagerechte nach der Höhe ihrer Grenze, stehende nach ihrer Stelle in der Wand
        int Beam(int line, int salt) => (int)(Hashing.Hash(0x7b3a, line, plane, salt) % 5);
        int Wood(int line, int at, int salt) => Masonry.TileOf(Masonry.TileTimber + (int)(Hashing.Hash(0x51c7, line, at, plane * 4 + salt) % 3));

        // Schwelle und Rähm gehen durch, die Ständer stehen dazwischen
        Put(0, 0, 16, low, 0, 1, Wood(wy, along, 0), up, 0, dv: Beam(wy, 0) * row - 1 + low / 16);
        Put(0, 16 - high, 16, 16, 0, 1, Wood(wy + 1, along, 0), down, 0, dv: Beam(wy + 1, 0) * row + (high < full ? 3 * texel : 0));
        Put(0, low, left, 16 - high, 0, 1, Wood(along, wy, 1), after, 1, dv: Beam(along, 1) * row + (left < full ? 3 * texel : 0));
        Put(16 - right, low, 16, 16 - high, 0, 1, Wood(along + 1, wy, 1), before, 1, dv: Beam(along + 1, 1) * row - 1 + right / 16);

        // Gefach, hinter dem Rahmen weitergeführt: Sonst blitzte an den Stößen der Balken der Himmel durch. Am freien Rand endet es mitten hinter dem Balken, denn an
        // der Blockkante läge sein Rand schon in der Fläche der anderen Hausseite und schimmerte dort hervor.
        ulong patch = Hashing.Hash(0x2f19, along, wy, plane);
        Put(left < full ? 0 : half, low < full ? 0 : half, right < full ? 16 : 16 - half, high < full ? 16 : 16 - half, 1, 2, Masonry.TileOf(Masonry.TimberFillTile(id)), 0, du: (patch & 31) * texel, dv: (patch >> 5 & 31) * texel);

        // Streben: ihre Enden stecken hinter dem Rahmen. An einer Hausecke lehnen beide Seiten spiegelgleich zur Ecke hin oder von ihr weg.
        var pattern = Masonry.PatternOf(id);
        int lean = pattern == TimberPattern.BraceRight ? 1 : -1;
        if (!onZ && near is not null && pattern is TimberPattern.BraceLeft or TimberPattern.BraceRight)
        {
            bool Open(int dx, int dz) => !BlockRegistry.Hides(near(dx, 0, dz));
            bool east = Open(1, 0), west = Open(-1, 0), south = Open(0, 1), north = Open(0, -1);
            if (east != west && south != north && east != south) lean = -lean;
        }
        const float reach = 9.9f, slim = 1.4f;
        void Brace(int side, float deep, int salt) => Put(8 - reach, 8 - slim, 8 + reach, 8 + slim, deep, 1, Wood(wy, along, salt), up | down, 0,
            (patch >> 10 + salt & 31) * texel, Beam(wy, salt) * row - 1 + (8 + slim) / 16, 45 * side);
        void Peg(float a, float b) => Put(a - 0.35f, b - 0.35f, a + 0.35f, b + 0.35f, -0.06f, 0, Masonry.TileOf(Masonry.TilePeg), 0);
        switch (pattern)
        {
            case TimberPattern.BraceLeft or TimberPattern.BraceRight: Brace(lean, 0.35f, 2); break;
            case TimberPattern.Cross: Brace(1, 0.35f, 2); Brace(-1, 0.6f, 3); break;
            case TimberPattern.Rail:
                Put(left, 8 - full / 2, 16 - right, 8 + full / 2, 0.2f, 1, Wood(wy, along, 2), up | down, 0, dv: Beam(wy, 2) * row - 1 + (8 + full / 2) / 16);
                Peg(left / 2, 8);
                Peg(16 - right / 2, 8);
                break;
        }
        // Holznägel, wo die Ständer ins Rähm zapfen
        Peg(left / 2, 16 - high / 2);
        Peg(16 - right / 2, 16 - high / 2);
    }
}
