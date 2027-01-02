using System.Collections.Concurrent;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

// Freies Einräumen (World/ShelfSpace.cs): wie viel Raum ein Regal hat und wie groß die Waren darin sind, beides aus den Modellen abgelesen
public static partial class Models
{
    // ---------------- Der Raum ----------------

    private static readonly ConcurrentDictionary<(ushort Id, int Mask), ShelfFrame> Frames = new();

    /// <summary>Der freie Raum in Regal oder Schrankteil; <paramref name="mask"/> sagt, wo das Regal weitergeht (<see cref="Shelves.Mask"/>).</summary>
    public static ShelfFrame ShelfFrame(ushort block, int mask)
    {
        bool cabinet = Cabinets.Is(block);
        ushort plain = cabinet ? Cabinets.Make(0, Cabinets.PartOf(block)) : (ushort)(block - Modern.FacingOf(block));
        return Frames.GetOrAdd((plain, cabinet ? 0 : mask), key => cabinet ? CabinetFrame(key.Id) : RackFrame(key.Id, key.Mask));
    }

    private static ShelfFrame CabinetFrame(ushort id) =>
        Hollow(CabinetForm(Cabinets.PartOf(id), CabinetDoors.None), 1.05f, 14.95f, 0.72f, 10, Cabinets.LowBoard, Cabinets.HighBoard);

    private static ShelfFrame RackFrame(ushort id, int mask)
    {
        bool left = (mask & Shelves.Left) != 0, right = (mask & Shelves.Right) != 0, branch = Modern.ItemOf(id) == Shelves.Branch;
        var wood = new List<ModelBox>(Connected(id, mask));
        // was das Nachbarregal über die Grenze streckt: der gemeinsame Pfosten
        if (left) wood.AddRange(Connected(id, mask & ~Shelves.Left | Shelves.Right).Select(b => Aside(b, -16)));
        if (right) wood.AddRange(Connected(id, mask & ~Shelves.Right | Shelves.Left).Select(b => Aside(b, 16)));
        float side = Shelves.IsStanding(id) ? 1.1f : 0.9f;
        return branch ? Hollow(wood, left ? 0 : 0.95f, right ? 16 : 15.2f, 0.9f, 7.9f, Shelves.LowBoard, Shelves.HighBoard)
            : Hollow(wood, left ? 0 : side, right ? 16 : 16 - side, 0.72f, 7.9f, Shelves.LowBoard, Shelves.HighBoard);
    }

    private static ModelBox Aside(ModelBox b, float x) => b with { X0 = b.X0 + x, X1 = b.X1 + x, Ox = b.Ox + x };

    /// <summary>So viel darf ein Brett höher stehen als sein Boden, ohne im Weg zu sein: Rinde und Schnur sind uneben (Pixel).</summary>
    private const float Uneven = 0.3f;

    /// <summary>Über jeder Zelle der beiden Böden das unterste Holz suchen: Jeder Quader wird dicht an dicht abgetastet, so stimmt es auch für schräge Streben.</summary>
    private static ShelfFrame Hollow(IEnumerable<ModelBox> wood, float x0, float x1, float z0, float z1, float low, float high)
    {
        const int n = World.ShelfFrame.Cells;
        const float step = 0.12f, skin = 0.02f;
        float[][] clear = [new float[n * n], new float[n * n]];
        float[] tops = [low, high];
        Array.Fill(clear[0], high - low);
        Array.Fill(clear[1], 16 - high);
        foreach (var b in wood)
        {
            if (b.Cross) continue;
            int Steps(float a, float c) => System.Math.Max(1, (int)MathF.Ceiling((c - a - 2 * skin) / step));
            int nx = Steps(b.X0, b.X1), ny = Steps(b.Y0, b.Y1), nz = Steps(b.Z0, b.Z1);
            for (int i = 0; i <= nx; i++)
            for (int j = 0; j <= ny; j++)
            for (int k = 0; k <= nz; k++)
            {
                if (i != 0 && i != nx && j != 0 && j != ny && k != 0 && k != nz) continue; // die Haut genügt
                float At(float a, float c, int at, int of) => a + skin + (c - a - 2 * skin) * at / of;
                var (x, y, z) = Rotate(b, At(b.X0, b.X1, i, nx), At(b.Y0, b.Y1, j, ny), At(b.Z0, b.Z1, k, nz), normal: false);
                if (x <= x0 || x >= x1 || z <= z0 || z >= z1) continue; // dahinter steht ohnehin nichts
                int cell = System.Math.Clamp((int)(z / World.ShelfFrame.Cell), 0, n - 1) * n + System.Math.Clamp((int)(x / World.ShelfFrame.Cell), 0, n - 1);
                for (int s = 0; s < 2; s++)
                    if (y > tops[s] + Uneven && y < 16) clear[s][cell] = MathF.Min(clear[s][cell], y - skin - tops[s]);
            }
        }
        return new(x0, x1, z0, z1, low, high, clear);
    }

    // ---------------- Die Waren ----------------

    /// <summary>Ein Stück oder Stapel, fertig verkleinert, nach vorn gedreht, der Fuß in der Mitte bei 0 (Blöcke), und sein Platzbedarf.</summary>
    private sealed record StockPile(MeshData Mesh, ShelfSize Size);

    /// <summary>Größte Ware auf einem Boden (Pixel): im Regal wie früher auf einem Platz, im Schrank etwas tiefer und wegen der Decke etwas niedriger.</summary>
    private static readonly (float X, float Y, float Z) RackRoom = (3.35f, 5.75f, 5.6f), CabinetRoom = (3.35f, 5.1f, 6.4f);

    private const int SizesKept = 4096, StocksKept = 384;

    private static readonly ConcurrentDictionary<(bool Cabinet, ushort Id, int Count, int Extra, int Look), ShelfSize> Sizes = new();
    private static readonly ConcurrentDictionary<(bool Cabinet, ushort Id, int Count, MeshData Body), StockPile> Stocks = new();

    /// <summary>So viel Platz braucht dieses Stück oder dieser Stapel im Regal (im Schrank: <paramref name="cabinet"/>), abgelesen von dem, was man sieht.</summary>
    public static ShelfSize ShelfSizeOf(ItemStack s, bool cabinet, GunBook? guns)
    {
        int count = System.Math.Clamp(s.Count, 1, Shelves.PerPlace(ContainerKind.Shelf, s.Id));
        // was sich an Data ständig ändert, ist die Frische; die Größe hängt nicht an ihr
        var key = (cabinet, s.Id, count, GrowBags.IsLive(s.Id) ? 0 : s.Extra, s.Hue << 8 | Hardening.Look(s));
        if (Sizes.TryGetValue(key, out var size)) return size;
        if (Sizes.Count >= SizesKept) Sizes.Clear();
        return Sizes[key] = StockOf(s, cabinet, guns).Size;
    }

    private static StockPile StockOf(ItemStack s, bool cabinet, GunBook? guns)
    {
        int count = System.Math.Clamp(s.Count, 1, Shelves.PerPlace(ContainerKind.Shelf, s.Id));
        var body = Item(s, guns);
        if (Stocks.TryGetValue((cabinet, s.Id, count, body), out var known)) return known;
        var pile = Stock(s, count, cabinet, guns);
        if (!ReferenceEquals(Item(s, guns), body)) return pile; // wird jedes Mal neu gebaut (Waffen): nicht merken
        if (Stocks.Count >= StocksKept) Stocks.Clear();
        return Stocks[(cabinet, s.Id, count, body)] = pile;
    }

    /// <summary>
    /// Ein Ding oder einen kleinen Stapel aufbauen. Die Größe gilt für den vollen Stapel, sonst schrumpfte das erste Brot, wenn ein zweites dazukommt. Flaches liegt aufeinander, Hohes steht
    /// nebeneinander; was da ist, steht um die Mitte verteilt.
    /// </summary>
    private static StockPile Stock(ItemStack s, int count, bool cabinet, GunBook? guns)
    {
        int per = Shelves.PerPlace(ContainerKind.Shelf, s.Id);
        var room = cabinet ? CabinetRoom : RackRoom;
        var m = new MeshData();
        var body = GoodsBody(s, guns);
        if (per > 1) body = Laid(body, GoodsBody(SizedLike(s.Id)));
        if (body.IsEmpty) return new(m, new(1, 1, 1));
        var like = SizeOf(s.Id, per > 1);
        var (low, high) = BoundsOf(like ?? body);
        if (GrowBags.IsLive(s.Id))
        {
            // ein Sack braucht den Platz, den er voller Pilze hat: So stößt nichts an, wenn er wächst
            float k = MathF.Min(GoodsScale, (room.X - 0.1f) / (2 * BagAside)), back = low.Z * 16, mid = (back + BagAhead - 8) / 2;
            Put(m, body, k, 0, 0, (8, 0, 8), ((low.X + high.X) / 2, low.Y, mid / 16), 1, 0);
            return new(Centred(m), new(2 * BagAside * k, (BagAhead - 8 - back) * k, BagAbove * k));
        }
        const float sway = 4; // Grad, um die ein Stück im Stapel verdreht liegt
        float w = MathF.Max(0.01f, (high.X - low.X) * 16), h = MathF.Max(0.01f, (high.Y - low.Y) * 16), d = MathF.Max(0.01f, (high.Z - low.Z) * 16);
        (int X, int Y, int Z) grid = (1, 1, 1);
        float scale = 0, best = 0, skew = per > 1 ? SinCos(sway).S : 0;
        foreach (var g in per <= 1 ? [(1, 1, 1)] : per == 2 ? [(1, 1, 2)] : ((int X, int Y, int Z)[])[(2, 1, 2), (1, 2, 2), (1, 4, 1), (2, 2, 1)])
        {
            float fits = MathF.Min(GoodsScale, MathF.Min(room.X / (g.X * w + d * skew), MathF.Min(room.Y / (g.Y * h), room.Z / (g.Z * d + w * skew))));
            float worth = g.Y == 1 ? fits * 1.3f : fits; // lieber etwas kleiner nebeneinander als gestapelt: Eier und Beeren türmt niemand auf
            if (worth > best * 1.02f) (grid, scale, best) = (g, fits, worth);
        }
        if (like is not null)
        {
            (low, high) = BoundsOf(body);
            (w, h, d) = ((high.X - low.X) * 16, (high.Y - low.Y) * 16, (high.Z - low.Z) * 16);
        }
        int lower = grid.X * grid.Z, floor = System.Math.Min(count, lower), rows = (floor + grid.X - 1) / grid.X;
        for (int n = 0; n < count; n++)
        {
            int y = n / lower, z = n % lower / grid.X, x = n % lower % grid.X;
            // die untere Lage steht um die Mitte, was darauf liegt, liegt genau auf einem darunter
            float ox = (x - (y > 0 ? grid.X - 1 : System.Math.Min(grid.X, floor - z * grid.X) - 1) / 2f) * w * scale, oz = (((y > 0 ? grid.Z : rows) - 1) / 2f - z) * d * scale;
            float yaw = per > 1 ? ((float)Gen.Hashing.Unit(5101, s.Id, n, 1) - 0.5f) * 2 * sway : 0;
            Put(m, body, scale, yaw, 0, (8 + ox, y * h * scale, 8 + oz), ((low.X + high.X) / 2, low.Y, (low.Z + high.Z) / 2), 1, 0);
        }
        var (a, b) = BoundsOf(m);
        float cx = (a.X + b.X) / 2, cz = (a.Z + b.Z) / 2;
        var size = new ShelfSize((b.X - a.X) * 16, (b.Z - a.Z) * 16, b.Y * 16);
        if (GrowBags.IsSterile(s.Id) && Mushrooms.All.FirstOrDefault(k => GrowBags.WhyNot(s.Id, k) is null) is { } kind)
        {
            // beimpft man ihn im Regal, muss er dort stehen bleiben können: Er hält den Platz der Pilze schon frei
            var grown = StockOf(GrowBags.Plant(s.Id, kind), cabinet, guns).Size;
            size = new(MathF.Max(size.Wide, grown.Wide), MathF.Max(size.Deep, grown.Deep), MathF.Max(size.High, grown.High));
        }
        return new(Centred(m, cx, cz), size);
    }

    /// <summary>Den Fuß der Ware von der Blockmitte nach 0 rücken.</summary>
    private static MeshData Centred(MeshData m, float cx = 0.5f, float cz = 0.5f)
    {
        for (int i = 0; i < m.Positions.Count; i += 3)
        {
            m.Positions[i] -= cx;
            m.Positions[i + 2] -= cz;
        }
        return m;
    }

    /// <summary>
    /// Was in Regal oder Schrank steht, jedes Stück an seiner Lage (<see cref="ShelfSpot"/>, gepackt). Ohne Lagen stehen die Dinge auf den alten Plätzen.
    /// </summary>
    private static void EmitStock(MeshData m, int facing, bool cabinet, IReadOnlyList<ItemStack> items, IReadOnlyList<int>? spots, float sky, float light, GunBook? guns)
    {
        var (low, high) = cabinet ? (Cabinets.LowBoard, Cabinets.HighBoard) : (Shelves.LowBoard, Shelves.HighBoard);
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].IsEmpty) continue;
            var spot = (spots is not null && i < spots.Count ? ShelfSpot.Unpack(spots[i]) : null) ?? ShelfRules.OldPlace(i, cabinet);
            Put(m, StockOf(items[i], cabinet, guns).Mesh, 1, spot.Turn * ShelfSpot.Step, facing, (spot.Px, spot.Board == 1 ? high : low, spot.Pz), (0, 0, 0), sky, light);
        }
    }
}
