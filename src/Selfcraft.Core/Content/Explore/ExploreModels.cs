using Selfcraft.Core.World;
using Selfcraft.Core.Meshing;

namespace Selfcraft.Core.Content.Explore;

/// <summary>
/// Die Körper des Pakets in Pixeln (16 je Block): Krüge, Versetzer, Spitzen und die Dinge in der Hand. <paramref name="t"/> ist die erste Kachel des Pakets.
/// </summary>
public static class ExploreModels
{
    private static ModelBox B(float x0, float y0, float z0, float x1, float y1, float z1, int tile, int top = -1) =>
        new(x0, y0, z0, x1, y1, z1, tile, -1, TopTile: top);

    /// <summary>Flache achteckige Scheibe aus drei Quadern, die sich nicht überlappen.</summary>
    private static void Disc(List<ModelBox> l, float r, float y0, float y1, int tile, int top = -1)
    {
        float a = r * 0.55f;
        l.Add(B(8 - a, y0, 8 - r, 8 + a, y1, 8 + r, tile, top));
        l.Add(B(8 - r, y0, 8 - a, 8 - a, y1, 8 + a, tile, top));
        l.Add(B(8 + a, y0, 8 - a, 8 + r, y1, 8 + a, tile, top));
    }

    public static IReadOnlyList<ModelBox>? Block(ushort id, int t)
    {
        if (ExploreIds.IsJar(id)) return Jar(ExploreIds.KindOf(id), t);
        if (ExploreIds.IsVersetzer(id)) return Versetzer(ExploreIds.StateOf(id), t);
        return id == ExploreIds.Spikes ? Spikes(t) : null;
    }

    public static IReadOnlyList<ModelBox>? Item(ushort id, int t)
    {
        if (Block(id, t) is { } block) return block;
        return id switch
        {
            ExploreIds.Glider => Bundle(t),
            ExploreIds.GliderPlan => Scroll(t),
            ExploreIds.TreasureMap => Folded(t),
            ExploreIds.ResonanceCore => Resonance(t),
            _ => null,
        };
    }

    /// <summary>Ein Krug: Fuß, Bauch, Schulter, Hals, Lippe; jede Art hat ihre Form und ihren Schmuck.</summary>
    private static List<ModelBox> Jar(JarKind kind, int t)
    {
        var (clay, profile, band) = kind switch
        {
            JarKind.Supply => (ExploreArt.ClaySupply, new[] { (3.4f, 1.5f), (5f, 3f), (5.6f, 4f), (4.6f, 2.5f), (2.4f, 2f), (3f, 1f) }, ExploreArt.ClayOre),
            JarKind.Craft => (ExploreArt.ClayCraft, new[] { (4.4f, 1f), (5.8f, 3f), (5.8f, 2.5f), (4.6f, 1.5f), (3.6f, 1f), (4f, 1f) }, ExploreArt.ClaySupply),
            JarKind.Ore => (ExploreArt.ClayOre, new[] { (3f, 2f), (4f, 3f), (4.4f, 5f), (3.6f, 2f), (2.8f, 1.5f), (3.4f, 1f) }, ExploreArt.ClayTech),
            JarKind.Treasure => (ExploreArt.ClayTreasure, new[] { (3f, 2f), (4.8f, 3f), (5.2f, 3.5f), (3.8f, 2f), (2.2f, 2.5f), (3.2f, 1f) }, ExploreArt.BandGold),
            // bauchig mit weiter Öffnung für Stiele; hoch und schlank wie ein Butterfass
            JarKind.Tool => (WareTiles.Tile(WareTiles.Jar0) - t, new[] { (4f, 1f), (5.2f, 2.5f), (5.6f, 5f), (5f, 2f), (4.4f, 1.5f), (5f, 1f) }, ExploreArt.PlateRust),
            JarKind.Farm => (WareTiles.Tile(WareTiles.Jar0 + 1) - t, new[] { (4.6f, 1.5f), (5.2f, 3f), (4.6f, 3.5f), (3.8f, 3f), (3.2f, 2f), (3.8f, 1f) }, ExploreArt.Strap),
            _ => (ExploreArt.ClayTech, new[] { (4f, 1.5f), (4.8f, 4f), (4.8f, 3f), (3.6f, 2f), (2.6f, 1.5f), (3.2f, 1f) }, ExploreArt.BandCopper),
        };
        var l = new List<ModelBox>();
        float y = 0;
        for (int i = 0; i < profile.Length; i++)
        {
            var (r, h) = profile[i];
            Disc(l, r, y, y + h, t + clay);
            y += h;
            if (i == 2) // das Band um den dicksten Teil
            {
                Disc(l, r + 0.25f, y - 1, y - 0.2f, t + band);
            }
        }
        Disc(l, profile[^1].Item1 - 1.2f, y, y + 0.2f, t + ExploreArt.JarMouth);
        if (kind == JarKind.Tool) // zwei Stiele schauen heraus
        {
            l.Add(new(6.2f, y + 0.2f, 7.2f, 7.4f, y + 2.6f, 8.4f, t + ExploreArt.Wood));
            l.Add(new(8.8f, y + 0.2f, 8.4f, 9.8f, y + 1.6f, 9.4f, t + ExploreArt.Wood));
        }
        else if (kind == JarKind.Farm) // Henkel zu beiden Seiten
            foreach (float side in new[] { 2f, 12.6f })
            {
                l.Add(new(side, 9.4f, 7.2f, side + 1.4f, 11.8f, 8.8f, t + clay));
                l.Add(new(side < 8 ? side + 1.4f : 11.2f, 11, 7.2f, side < 8 ? 4.8f : side, 11.8f, 8.8f, t + clay));
            }
        return l;
    }

    /// <summary>Der Versetzer: eine flache Platte mit Spule und Kern. Je Zustand fehlen Teile.</summary>
    private static List<ModelBox> Versetzer(VersetzerState state, int t)
    {
        int plate = t + (state == VersetzerState.Broken ? ExploreArt.PlateRust : ExploreArt.Plate), coil = t + ExploreArt.Coil;
        var l = new List<ModelBox> { B(1, 0, 1, 15, 2, 15, plate) };
        if (state == VersetzerState.Broken)
        {
            // verbogene Reste
            l.Add(B(2, 2, 2, 6, 3.4f, 5, plate));
            l.Add(B(10, 2, 11, 14, 2.8f, 13, plate));
            l.Add(B(5.5f, 2, 10, 7, 2.6f, 12, t + ExploreArt.Rust));
            l.Add(B(9, 2, 4, 12, 2.4f, 5.4f, t + ExploreArt.Rust));
            Disc(l, 2.5f, 2, 2.4f, t + ExploreArt.JarMouth);
            // abgerissene Spulen und eine hochgebogene Deckplatte, damit man sieht, dass hier etwas war
            l.Add(B(3, 2, 7, 4.6f, 5.5f, 8.6f, coil));
            l.Add(B(11.4f, 2, 7.6f, 13, 4, 9.2f, coil));
            l.Add(B(7.4f, 2, 12.4f, 9, 6.4f, 13.6f, coil));
            l.Add(B(9.5f, 2, 1.5f, 14.5f, 3, 4, t + ExploreArt.Plate));
            l.Add(B(12.5f, 3, 1.5f, 14.5f, 5.2f, 4, t + ExploreArt.Plate));
            return l;
        }
        // die Deckplatten: vier Stücke um die Mitte
        foreach (var (x, z) in new[] { (1.5f, 1.5f), (10, 1.5f), (1.5f, 10), (10, 10) })
            l.Add(B(x, 2, z, x + 4.5f, 3, z + 4.5f, t + ExploreArt.Plate));
        if (state >= VersetzerState.Coils)
            foreach (var (x0, z0, x1, z1) in new[] { (4f, 6.5f, 5.5f, 9.5f), (10.5f, 6.5f, 12f, 9.5f), (6.5f, 4f, 9.5f, 5.5f), (6.5f, 10.5f, 9.5f, 12f) })
                l.Add(B(x0, 2, z0, x1, 3.6f, z1, coil));
        if (state >= VersetzerState.Idle)
        {
            Disc(l, 2.6f, 2, 3.4f, t + ExploreArt.Plate, t + (state == VersetzerState.Ready ? ExploreArt.CoreGlow : ExploreArt.CoreDull));
            Disc(l, 1.4f, 3.4f, 3.9f, t + (state == VersetzerState.Ready ? ExploreArt.CoreGlow : ExploreArt.CoreDull));
        }
        return l;
    }

    private static List<ModelBox> Spikes(int t)
    {
        var l = new List<ModelBox>();
        int rust = t + ExploreArt.Rust;
        for (int i = 0; i < 3; i++)
        for (int j = 0; j < 3; j++)
        {
            float x = 2.5f + i * 4.5f, z = 2.5f + j * 4.5f, high = (i + j) % 2 == 0 ? 8 : 6.5f;
            l.Add(B(x - 1, 0, z - 1, x + 1, 1.5f, z + 1, t + ExploreArt.Plate));
            l.Add(B(x - 0.55f, 1.5f, z - 0.55f, x + 0.55f, high * 0.7f, z + 0.55f, rust));
            l.Add(B(x - 0.25f, high * 0.7f, z - 0.25f, x + 0.25f, high, z + 0.25f, rust));
        }
        return l;
    }

    /// <summary>Der zusammengelegte Gleitschirm: Stangen, gerolltes Tuch und Riemen.</summary>
    private static List<ModelBox> Bundle(int t)
    {
        int wood = t + ExploreArt.Wood, cloth = t + ExploreArt.Cloth, strap = t + ExploreArt.Strap;
        return
        [
            B(1, 1, 6.5f, 15, 3, 8, wood), B(1, 1, 8.5f, 15, 3, 10, wood), B(2, 2.6f, 5, 14, 4, 6.4f, wood),
            B(3, 3, 6, 13, 6, 10.5f, cloth), B(3.5f, 6, 6.5f, 12.5f, 7, 10, cloth),
            B(5, 0.8f, 4.8f, 6, 7.2f, 11.2f, strap), B(10, 0.8f, 4.8f, 11, 7.2f, 11.2f, strap),
        ];
    }

    private static List<ModelBox> Scroll(int t)
    {
        int paper = t + ExploreArt.Paper;
        return
        [
            B(2, 0, 3, 14, 0.4f, 13, paper, t + ExploreArt.Drawing), B(1, 0, 3, 3, 1.8f, 13, paper), B(13, 0, 3, 15, 1.8f, 13, paper),
            B(7.2f, 0.4f, 3, 8.8f, 0.7f, 13, t + ExploreArt.Strap),
        ];
    }

    private static List<ModelBox> Folded(int t)
    {
        int paper = t + ExploreArt.Paper;
        return [B(2, 0, 3, 14, 0.5f, 13, paper), B(2.5f, 0.5f, 3.5f, 9, 1, 12.5f, paper), B(9, 0.5f, 6, 11.5f, 0.7f, 8.5f, t + ExploreArt.ClayTreasure)];
    }

    private static List<ModelBox> Resonance(int t)
    {
        var l = new List<ModelBox>();
        Disc(l, 3.6f, 0, 2, t + ExploreArt.BandCopper);
        Disc(l, 2.6f, 2, 9, t + ExploreArt.CoreGlow);
        Disc(l, 3.6f, 9, 11, t + ExploreArt.BandCopper);
        for (int i = 0; i < 4; i++)
        {
            float x = i < 2 ? 4.4f : 10.8f, z = i % 2 == 0 ? 4.4f : 10.8f;
            l.Add(B(x, 1, z, x + 0.8f, 10, z + 0.8f, t + ExploreArt.Plate));
        }
        return l;
    }
}
