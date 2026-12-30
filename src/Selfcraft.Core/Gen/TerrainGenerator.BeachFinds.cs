using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>Große Funde am Meeresstrand: Walgerippe, Bootswracks und einzelne Stücke Strandgut aus dem Zierat (<see cref="Clutter"/>).</summary>
public sealed partial class TerrainGenerator
{
    /// <summary>
    /// Anteile der Felder, die nach einem Platz für ein Walgerippe, ein Bootswrack und zweimal für ein einzelnes Stück suchen (vorläufig von Claude).
    /// Fündig wird nur, wer dabei auf flachen Sand am Meer trifft: auf 3 × 3 km mit einem Stück Küste etwa 4 Wale, 20 Wracks und 85 einzelne Stücke.
    /// </summary>
    public const double WhaleShare = 0.09, ShipwreckShare = 0.2, FlotsamShare = 0.55;

    /// <summary>Ein Teil einer Form: sein Kennwort und sein Feld bei Blickrichtung 0.</summary>
    private readonly record struct FindPart(string Key, int X, int Z, int Turn = 0);

    /// <summary>Das Gerippe liegt mit dem Schädel nach Osten, wie die Modelle: Schwanz, Wirbel, Rippen, Schädel, daneben die Flossen.</summary>
    private static readonly FindPart[] WhaleParts =
    [
        new("whale_skull", 3, 0), new("whale_ribs", 1, 0), new("whale_ribs", 0, 0), new("whale_ribs", -1, 0), new("whale_spine", -2, 0), new("whale_spine", -3, 0),
        new("whale_tail", -4, 0), new("whale_limb", 1, 2), new("whale_limb", 0, -2, 2),
    ];

    /// <summary>Wracks, der Bug nach Osten: ein kleines, ein langes mit offenen Spanten und ein auseinandergebrochenes.</summary>
    private static readonly FindPart[][] WreckParts =
    [
        [new("boat_bow", 1, 0), new("boat_middle", 0, 0), new("boat_stern", -1, 0), new("oar_broken", 0, 2), new("wreck_planks", -3, 1)],
        [new("boat_bow", 2, 0), new("boat_middle", 1, 0), new("boat_middle", 0, 0), new("boat_ribs", -1, 0), new("boat_stern", -2, 0), new("wreck_mast", 1, -2)],
        [new("boat_bow", 3, 0), new("boat_middle", 2, 0), new("boat_ribs", 1, 0), new("wreck_planks", 0, 1, 1), new("boat_stern", -2, 1), new("rope_heap", 1, 2)],
    ];

    /// <summary>
    /// Was einzeln angeschwemmt wird. Teile, die nur in einem Gerippe oder Rumpf etwas hermachen, fehlen hier; Knochen eines Wals sind seltener als der Rest.
    /// </summary>
    public static readonly string[] FlotsamKeys =
    [
        .. Clutter.All.Where(p => (p.In & ClutterPlace.Beach) != 0 && p.Key is not ("whale_ribs" or "whale_spine" or "whale_tail" or "boat_bow" or "boat_middle" or "boat_stern"))
            .SelectMany(p => Enumerable.Repeat(p.Key, p.Key.StartsWith("whale_") ? 1 : 3)),
    ];

    /// <summary>Liegt in der Nähe offenes Meer? Ein Flussufer auf Höhe des Meeres zählt nicht: Dort strandet kein Wal.</summary>
    private bool SeaNear(int x, int z)
    {
        for (int k = 0; k < 16; k++)
        {
            double a = k * System.Math.PI / 4, far = k < 8 ? 22 : 44;
            int px = x + (int)(System.Math.Cos(a) * far), pz = z + (int)(System.Math.Sin(a) * far);
            if (IsSeaCountry(px, pz) && GroundAt(px, pz) is { Flooded: true, Water: Sea, Height: <= Sea - 3 } && !IsRiver(px, pz)) return true;
        }
        return false;
    }

    private sealed partial class DetailCell
    {
        private void BeachFinds()
        {
            if (Roll(500, 0) < WhaleShare)
                for (int attempt = 0; attempt < 24 && !BeachForm(DetailKind.Whale, 500, attempt); attempt++) { }
            if (Roll(510, 0) < ShipwreckShare)
                for (int attempt = 0; attempt < 24 && !BeachForm(DetailKind.Shipwreck, 510, attempt); attempt++) { }
            for (int slot = 0; slot < 2; slot++)
                if (Roll(520 + slot, 0) < FlotsamShare)
                    for (int attempt = 0; attempt < 8 && !BeachForm(DetailKind.Flotsam, 520 + slot, attempt); attempt++) { }
        }

        /// <summary>
        /// Legt eine Form auf ebenen Sand am Meer, in eine von vier Richtungen gedreht. Alle Teile liegen gleich hoch; die Felder, in die sie ragen, sind
        /// ebenfalls frei, nicht höher und höchstens einen Block tiefer.
        /// </summary>
        private bool BeachForm(DetailKind kind, int salt, int attempt)
        {
            var (x, z) = Spot(salt, attempt);
            var g = gen.GroundAt(x, z);
            if (g.Flooded || g.Water != Sea || g.Height > Sea + 2 || gen.TopAt(x, z) != BlockIds.Sand || !gen.SeaNear(x, z)) return false;
            double U(int n) => Hashing.Unit(gen.Seed + 9560, x, n, z);
            int turn = (int)(U(0) * 4);
            FindPart[] parts = kind == DetailKind.Whale ? WhaleParts : kind == DetailKind.Shipwreck ? WreckParts[(int)(U(1) * WreckParts.Length)]
                : [new(FlotsamKeys[(int)(U(1) * FlotsamKeys.Length)], 0, 0)];
            var blocks = new Dictionary<(int X, int Y, int Z), ushort>();
            foreach (var part in parts)
            {
                var (dx, dz) = (part.X, part.Z);
                for (int i = 0; i < turn; i++) (dx, dz) = (-dz, dx);
                int px = x + dx, pz = z + dz;
                if (!Free(px, pz) || gen.TopAt(px, pz) != BlockIds.Sand || gen.SurfaceHeight(px, pz) != g.Height) return false;
                ushort id = Clutter.Make(Clutter.Find(part.Key), false, (part.Turn + turn) & 3);
                blocks[(px, g.Height + 1, pz)] = id;
                foreach (var (ox, oy, oz) in Clutter.ReachOf(id))
                {
                    if (oy == 0 && (!Free(px + ox, pz + oz) || g.Height - gen.SurfaceHeight(px + ox, pz + oz) is < 0 or > 1)) return false;
                    blocks.TryAdd((px + ox, g.Height + 1 + oy, pz + oz), BlockIds.Air);
                }
            }
            return Add(kind, x, z, [.. blocks.Select(b => new DetailBlock(b.Key.X, b.Key.Y, b.Key.Z, b.Value))], 1);
        }
    }
}
