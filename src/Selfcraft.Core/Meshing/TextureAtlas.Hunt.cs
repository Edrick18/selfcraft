using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Jagd: die Symbole der Pfeilspitzen; Pfeile, Bögen und Speere werden aus ihren Modellen gezeichnet.</summary>
public static partial class TextureAtlas
{
    // ---------------- Symbole aus den Modellen ----------------

    /// <summary>Kachel → Gegenstand: Jedes Werkzeug mit eigenem Körper zeigt im Symbol diesen Körper (auch Feuerbohrer und Zangen).</summary>
    private static readonly System.Lazy<System.Collections.Generic.Dictionary<int, ushort>> ToolIcons = new(() =>
        ItemRegistry.All.Where(d => d.Tool is not null && Models.Tool(d.Id) is not null)
            .GroupBy(d => d.Tile).ToDictionary(g => g.Key, g => g.First().Id));

    /// <summary>Außer den Werkzeugen: Pfeile, Bolzen, Wurfspieße und Bögen, die keine Werkzeugwerte haben.</summary>
    private static bool IsModelIcon(int tile) =>
        ToolIcons.Value.ContainsKey(tile)
        || World.BigGates.IsIconTile(tile)
        || tile is >= BlockRegistry.TileWashPan and <= BlockRegistry.TileWashPanGravel
        || tile is BlockRegistry.TileFlintArrow or BlockRegistry.TileStoneArrow or BlockRegistry.TileBow
        || tile >= BlockRegistry.TileHunt0 && tile < BlockRegistry.TileForms0
        || IsShieldTile(tile)
        // neue Materialien: Geschosse stehen in der Teileliste hinter der schweren Zange
        || tile >= BlockRegistry.TileMaterials0 && tile < BlockRegistry.TileStoneAge0
           && ToolMaterials.TileContent(tile).Part is >= MaterialPart.Arrowhead
        || tile >= BlockRegistry.TileStoneAge0 && tile < BlockRegistry.TileArmorPart0 && StoneAgeMaterials.TileContent(tile).Part == StoneAgePart.Arrow;

    private static ushort IconItem(int tile) => ToolIcons.Value.TryGetValue(tile, out var tool) ? tool : tile switch
    {
        BlockRegistry.TileFlintArrow => ItemIds.FlintArrow,
        BlockRegistry.TileStoneArrow => ItemIds.StoneArrow,
        BlockRegistry.TileBow => ItemIds.SimpleBow,
        _ when IsShieldTile(tile) => Items.Shields.IdAt(tile - BlockRegistry.TileShields0),
        _ when World.BigGates.IsIconTile(tile) => World.BigGates.IconItem(tile),
        _ when tile >= BlockRegistry.TileStoneAge0 =>
            StoneAgeMaterials.Id(StoneAgeMaterials.TileContent(tile).Material.Stuff, StoneAgeMaterials.TileContent(tile).Part!.Value),
        >= BlockRegistry.TileMaterials0 => ToolMaterials.Id(ToolMaterials.TileContent(tile).Material.Metal, ToolMaterials.TileContent(tile).Part!.Value),
        _ => (ushort)(ItemIds.FlatBow + tile - BlockRegistry.TileHunt0),
    };

    private static bool IsShieldTile(int tile) => tile >= BlockRegistry.TileShields0 && tile < BlockRegistry.TileShields0 + Items.Shields.NewItems;

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, (byte R, byte G, byte B, byte A)[]> ModelIcons = new();

    private static (byte R, byte G, byte B, byte A) ModelIconPixel(int tile, int x, int y) =>
        ModelIcons.GetOrAdd(tile, t => DrawModelIcon(t))[y * TileSize + x];

    /// <summary>Für die Form flacher Gegenstände im 16er-Raster: deckend, wenn eines der vier feinen Bildpunkte deckt.</summary>
    private static (byte R, byte G, byte B, byte A) ModelIconCoarse(int tile, int x, int y)
    {
        foreach (var (dx, dy) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) })
        {
            var p = ModelIconPixel(tile, x * 2 + dx, y * 2 + dy);
            if (p.A >= 128) return p;
        }
        return Clear;
    }

    /// <summary>
    /// Zeichnet ein Symbol: Pfeilspitzen wie die aus Stein, alles andere sieht aus wie sein Modell, von vorn gesehen und schräg wie
    /// die Werkzeuge. Dünnes (Sehnen, Federn) bekommt mindestens gut einen Bildpunkt Breite, der Rand wird dunkler. Mit <paramref name="look"/>
    /// glühend oder gehärtet (<see cref="Items.Hardening.Look"/>) und dann schon im gemeinsamen Ton (<see cref="PixelHi"/>).
    /// </summary>
    private static (byte R, byte G, byte B, byte A)[] DrawModelIcon(int tile) => DrawModelIcon(tile, IconItem(tile), 0);

    /// <summary>Das gemalte Symbol eines Bogens oder einer Armbrust in einer Holzart (<see cref="Models.WoodOf"/>), RGBA wie <see cref="BuildTileRgba"/>.</summary>
    public static byte[] WoodIcon(Items.ItemStack s)
    {
        var rgba = new byte[TileSize * TileSize * 4];
        var drawn = DrawModelIcon(-1, s.Id, Models.WoodOf(s));
        for (int i = 0; i < drawn.Length; i++) (rgba[i * 4], rgba[i * 4 + 1], rgba[i * 4 + 2], rgba[i * 4 + 3]) = drawn[i];
        return rgba;
    }

    private static (byte R, byte G, byte B, byte A)[] DrawModelIcon(int tile, ushort item, int wood, byte look = 0)
    {
        if (tile is >= BlockRegistry.TileWashPan and <= BlockRegistry.TileWashPanGravel) return DrawPanIcon(tile);
        if (World.BigGates.IsIconTile(tile)) // große Holztore: ihr Blatt schräg von vorn
            return DrawRayIcon(Models.BigGateItem(World.BigGates.IconItem(tile)), (0.5f, 0.4f, 0.75f), 0.95f);
        var icon = new (byte R, byte G, byte B, byte A)[TileSize * TileSize];
        var cell = new int[TileSize * TileSize]; // je Bildpunkt: welche Kachel des Modells (−1 = leer)
        System.Array.Fill(cell, -1);
        var at = new (int U, int V)[TileSize * TileSize]; // welcher Bildpunkt dieser Kachel, wie auf der Vorderseite des Körpers

        if (ToolMaterials.Of(item) is (var head, MaterialPart.Arrowhead))
        {
            int metal = ToolMaterials.SurfaceTile(head);
            for (int y = 0; y < TileSize; y++)
            for (int x = 0; x < TileSize; x++)
                if (Workpieces.ArrowheadCell(x / 2, y / 2)) (cell[y * TileSize + x], at[y * TileSize + x]) = (metal, (x, y));
        }
        else if ((look == 0 ? Models.IconShape(item, wood) : Models.Tool(item, look)) is { } boxes)
        {
            // Ecken aller Quader in der Bildebene: daraus Mitte und Maßstab
            float left = float.MaxValue, right = float.MinValue, low = float.MaxValue, high = float.MinValue;
            foreach (var b in boxes)
            {
                float r = b.RotZ * System.MathF.PI / 180, cos = System.MathF.Cos(r), sin = System.MathF.Sin(r);
                foreach (var (px, py) in new[] { (b.X0, b.Y0), (b.X1, b.Y0), (b.X0, b.Y1), (b.X1, b.Y1) })
                {
                    float rx = px * cos - py * sin, ry = px * sin + py * cos;
                    left = System.MathF.Min(left, rx); right = System.MathF.Max(right, rx);
                    low = System.MathF.Min(low, ry); high = System.MathF.Max(high, ry);
                }
            }
            // Schilde in einem Maßstab, damit man den Buckler am Bild vom Turmschild unterscheidet
            float scale = (TileSize - 2) / (IsShieldTile(tile) ? 16f : System.MathF.Max(right - left, high - low));
            float cx = (left + right) / 2, cy = (low + high) / 2, thin = 1.25f / scale;
            var front = new float[TileSize * TileSize];
            System.Array.Fill(front, float.MinValue);
            foreach (var b in boxes)
            {
                float r = b.RotZ * System.MathF.PI / 180, cos = System.MathF.Cos(r), sin = System.MathF.Sin(r);
                float gx = System.MathF.Max(0, thin - (b.X1 - b.X0)) / 2, gy = System.MathF.Max(0, thin - (b.Y1 - b.Y0)) / 2;
                for (int y = 0; y < TileSize; y++)
                for (int x = 0; x < TileSize; x++)
                {
                    float mx = cx + (x + 0.5f - TileSize / 2f) / scale, my = cy - (y + 0.5f - TileSize / 2f) / scale;
                    float ux = mx * cos + my * sin, uy = -mx * sin + my * cos;
                    if (ux < b.X0 - gx || ux > b.X1 + gx || uy < b.Y0 - gy || uy > b.Y1 + gy || b.Z1 <= front[y * TileSize + x]) continue;
                    front[y * TileSize + x] = b.Z1;
                    cell[y * TileSize + x] = b.Tile;
                    at[y * TileSize + x] = (Wrap(ux * 2), Wrap((16 - uy) * 2));
                }
            }
        }

        bool Empty(int x, int y) => x < 0 || y < 0 || x >= TileSize || y >= TileSize || cell[y * TileSize + x] < 0;
        for (int y = 0; y < TileSize; y++)
        for (int x = 0; x < TileSize; x++)
        {
            int c = cell[y * TileSize + x];
            if (c < 0) { icon[y * TileSize + x] = Clear; continue; }
            var color = Drawn(c, at[y * TileSize + x].U, at[y * TileSize + x].V); // die Fläche selbst, nicht ihre Durchschnittsfarbe
            if (look != 0 && !KeepsItsColor(c)) color = Earthy(color);
            // unten und rechts dunkel (Rand), oben und links hell (Licht von links oben)
            double light = Empty(x + 1, y) || Empty(x, y + 1) ? 0.62 : Empty(x - 1, y) || Empty(x, y - 1) ? 1.2 : 1.04;
            byte Part(byte v) => (byte)System.Math.Clamp(v * light, 0, 255);
            icon[y * TileSize + x] = (Part(color.R), Part(color.G), Part(color.B), 255);
        }
        return icon;
    }

    private static int Wrap(float texel) => (((int)System.MathF.Floor(texel) % TileSize) + TileSize) % TileSize;

    /// <summary>Waschpfanne (kein Körper): flache Holzschale von schräg oben, leer, mit Sand oder mit Kies.</summary>
    private static (byte R, byte G, byte B, byte A)[] DrawPanIcon(int tile)
    {
        var icon = new (byte R, byte G, byte B, byte A)[TileSize * TileSize];
        static double Ellipse(int x, int y, double cy, double rx, double ry)
        {
            double dx = (x + 0.5 - 16) / rx, dy = (y + 0.5 - cy) / ry;
            return dx * dx + dy * dy;
        }
        for (int y = 0; y < TileSize; y++)
        for (int x = 0; x < TileSize; x++)
        {
            double top = Ellipse(x, y, 15, 15.5, 10), side = Ellipse(x, y, 19, 14.5, 10);
            double n = Hashing.Unit(tile, x, y, 2) * 2 - 1;
            double grain = Hashing.Unit(308, x / 7, y / 2, 57) < 0.3 ? -18 : 0;
            if (top > 1)
            {
                // Außenwand: was unter dem Rand hervorschaut
                icon[y * TileSize + x] = side <= 1 && y > 15 ? Shade(108, 74, 42, n * 6 + grain + (x < 12 ? 10 : x > 22 ? -14 : 0)) : Clear;
                continue;
            }
            double light = (16 - x) * 0.5 + (15 - y) * 1.2;
            if (top > 0.74) icon[y * TileSize + x] = Shade(168, 122, 74, n * 6 + grain + light + (top > 0.93 ? -26 : 0));
            else if (tile != BlockRegistry.TileWashPan && Ellipse(x, y, 16, 12, 7) <= 1) icon[y * TileSize + x] = Filling(x, y, n);
            else icon[y * TileSize + x] = Shade(120, 84, 50, n * 5 + grain - light * 0.9 + (top < 0.3 ? 8 : 0));
        }
        return icon;

        (byte R, byte G, byte B, byte A) Filling(int x, int y, double n)
        {
            if (tile == BlockRegistry.TileWashPanSand)
                return Shade(216, 202, 156, n * 12 + (Hashing.Unit(307, x, y, 56) < 0.12 ? -36 : 0) + (15 - y) * 1.5);
            // Kies: runde Steine, je Feld von 4 × 4 Bildpunkten einer
            int cx = (x + (y / 4 % 2) * 2) / 4, cy = y / 4;
            double px = (x + (y / 4 % 2) * 2) % 4 - 1.5, py = y % 4 - 1.5;
            if (px * px + py * py > 3.2) return Shade(92, 80, 68, n * 6);
            var (r, g, b) = Hashing.Unit(309, cx, cy, 58) < 0.5 ? (158, 150, 146) : (118, 110, 106);
            return Shade(r, g, b, n * 8 - (px + py) * 9);
        }
    }
}
