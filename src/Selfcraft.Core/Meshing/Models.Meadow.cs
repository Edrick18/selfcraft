using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Körper der Gruppe Wiese (<see cref="Meadow"/>): Bündel in der Welt, dazu Kräuter, Speisen und Becher in der Hand, am Boden und als Symbol.</summary>
public static partial class Models
{
    private static readonly Dictionary<ushort, IReadOnlyList<ModelBox>?> MeadowCache = new();

    /// <summary>Körper eines Blocks der Gruppe, null für volle Würfel und Kreuzflächen.</summary>
    public static IReadOnlyList<ModelBox>? MeadowForm(ushort id)
    {
        lock (Lock)
        {
            if (MeadowCache.TryGetValue(id, out var cached)) return cached;
            var raw = Meadow.IsBundle(id) ? HerbBundleBoxes(id) : Meadow.IsChurn(id) ? ChurnBody() : ElevatorBlock(id);
            return MeadowCache[id] = raw is null ? null : Meadow.IsBundle(id) ? Separate(raw, 4, -8, []) : Separate(raw); // Bündel um die Blockmitte gemessen: ihre schrägen Teile sind oft fast parallel
        }
    }

    /// <summary>Körper eines Gegenstands der Gruppe um die Mitte 8 | 8 | 8.</summary>
    internal static IReadOnlyList<ModelBox>? MeadowItemForm(ushort id) => id switch
    {
        _ when Herbs.Is(id) => WildFlowerForm(id),
        _ when Meadow.IsBundle(id) => BundleInHand(id),
        BlockIds.Churn => ChurnInHand(),
        MeadowItems.KitchenHerbs => HerbHeap(id, Tint.Leaf, Tint.GreyLeaf, Tint.Red),
        MeadowItems.DriedChamomile => HerbHeap(id, Tint.White, Tint.Yellow, Tint.Leaf),
        MeadowItems.DriedMint => HerbHeap(id, Tint.BrightLeaf, Tint.DarkLeaf, Tint.PaleViolet),
        MeadowItems.CoughHerbs => HerbHeap(id, Tint.WoolLeaf, Tint.Leaf, Tint.Yellow),
        MeadowItems.WoundHerbs => HerbHeap(id, Tint.Leaf, Tint.Orange, Tint.Gold),
        MeadowItems.DriedFoxglove => HerbHeap(id, Tint.DarkLeaf, Tint.Magenta, Tint.PalePink),
        MeadowItems.ChamomileTea or MeadowItems.MintTea or MeadowItems.CoughTea => TeaInCup(id),
        MeadowItems.RawPemmican or MeadowItems.RawSaltPemmican or MeadowItems.Pemmican or MeadowItems.SaltPemmican => PemmicanBar(id),
        MeadowItems.Butter or MeadowItems.SaltButter or MeadowItems.HerbButter => ButterPat(id),
        MeadowItems.HerbMeat => Garnished(FoodMeat(true)),
        MeadowItems.HerbPoultry => Garnished(FoodBird(true)),
        MeadowItems.HerbFish => Garnished([.. FishesItem(ItemIds.FriedFillet)!]),
        _ => ElevatorItem(id),
    };

    /// <summary>Ein Häufchen zerriebener Kräuter: Krümel, eingerollte Blätter und ein paar Stängel in drei getrockneten Farben.</summary>
    private static List<ModelBox> HerbHeap(ushort id, Tint main, Tint second, Tint third)
    {
        float U(int i, int k) => (float)Hashing.Unit(9690 + id, i, k, 0);
        var l = new List<ModelBox> { PC(8, 6.6f, 8, 3.4f, 0.6f, 3.4f, Hb(main, true), 0, 20, 0), PC(8, 7.3f, 8, 2.5f, 0.7f, 2.5f, Hb(main, true), 0, 55, 0) };
        for (int i = 0; i < 34; i++)
        {
            float a = i * 2.39996f, r = 4.4f * MathF.Sqrt((i + 0.5f) / 34), y = 6.3f + 2.5f * (1 - r / 4.4f) + U(i, 0) * 0.3f, size = 0.55f + U(i, 1) * 0.45f;
            var tint = i % 7 == 3 ? third : i % 3 == 1 ? second : main;
            l.Add(PC(8 + MathF.Cos(a) * r, y, 8 + MathF.Sin(a) * r, size, 0.16f + U(i, 2) * 0.12f, size * 0.6f, Hb(tint, true), U(i, 3) * 60 - 30, U(i, 4) * 180, 0));
        }
        for (int i = 0; i < 5; i++)
        {
            float a = i * 1.26f + 0.4f, x = 8 + MathF.Cos(a) * 2.2f, z = 8 + MathF.Sin(a) * 2.2f;
            l.Add(PR(x - 0.14f, 7.6f, z - 1.7f, x + 0.14f, 7.88f, z + 1.7f, Hb(Tint.Stem, true), U(i, 5) * 30 - 15, U(i, 6) * 180, 0, x, 7.7f, z));
        }
        return l;
    }

    /// <summary>Der Tonbecher mit Tee: sein Spiegel in der Farbe der Sorte, darüber Dampf, obenauf ein Stück des Krauts.</summary>
    private static List<ModelBox> TeaInCup(ushort id)
    {
        var l = WareInHand(id)!;
        foreach (float x in new[] { 6.5f, 8.9f })
            for (int i = 0; i < 3; i++)
                l.Add(HB(x + (i % 2) * 0.6f, HandCupTop + 0.3f + i * 0.7f, 5.3f, x + 0.8f + (i % 2) * 0.6f, HandCupTop + 0.9f + i * 0.7f, 6.1f, HealingParts.Foil));
        float y = HandCupFull;
        if (id == MeadowItems.ChamomileTea)
        {
            PfPetals(l, Hb(Tint.White), 8.3f, y, 8.4f, 6, 10, 1.1f, 0.6f, 4);
            l.Add(PC(8.3f, y + 0.25f, 8.4f, 0.42f, 0.25f, 0.42f, Hb(Tint.Yellow)));
        }
        else if (id == MeadowItems.MintTea)
            foreach (float yaw in (float[])[20, 165]) HbLeaf(l, (8, y - 0.05f, 8), 1.7f, 1.1f, Tint.BrightLeaf, yaw, 8);
        else
        {
            l.Add(PR(6.7f, y - 0.05f, 7.9f, 9.5f, y + 0.2f, 8.2f, Hb(Tint.Stem), 0, 35, 0, 8, y, 8));
            for (int i = 0; i < 4; i++) l.Add(PC(7.2f + i * 0.55f, y + 0.1f, 8.5f - i * 0.38f, 0.36f, 0.16f, 0.36f, Hb(Tint.GreyLeaf), 0, i * 50, 0));
        }
        return l;
    }

    /// <summary>Ein gepresster Riegel: dunkles Fleisch, in dem helles Fett und rote Beeren stecken; getrocknet flacher und rissig, gesalzen mit weißer Kruste.</summary>
    private static List<ModelBox> PemmicanBar(ushort id)
    {
        bool dried = id is MeadowItems.Pemmican or MeadowItems.SaltPemmican, salted = id is MeadowItems.RawSaltPemmican or MeadowItems.SaltPemmican;
        int meat = Hb(salted ? Tint.SaltPemmikan : Tint.Pemmikan, dried);
        float U(int i, int k) => (float)Hashing.Unit(9695, i, k, salted ? 1 : 0);
        float top = dried ? 8.9f : 9.6f;
        var l = new List<ModelBox>
        {
            PB(3.2f, 6.4f, 5.4f, 12.8f, top, 10.6f, meat), PB(2.7f, 6.8f, 5.9f, 13.3f, top - 0.4f, 10.1f, meat), PB(3.7f, 6.6f, 5, 12.3f, top - 0.4f, 11, meat),
        };
        for (int i = 0; i < 15; i++)
        {
            float x = 3.8f + (i % 5) * 2 + U(i, 0) * 0.8f, z = 6 + i / 5 * 1.8f + U(i, 1) * 0.6f, half = 0.3f + U(i, 2) * 0.22f;
            l.Add(PC(x, top, z, half, 0.2f, half, Hb(i % 3 == 0 ? Tint.Berry : i % 3 == 1 ? Tint.Fat : Tint.Red, dried), 0, U(i, 3) * 90, 0));
        }
        for (int i = 0; i < 6; i++) // dasselbe an der Vorderseite
            l.Add(PC(4 + i * 1.5f + U(i, 4) * 0.5f, 7.2f + U(i, 5) * 1.2f, 11, 0.32f, 0.3f, 0.18f, Hb(i % 2 == 0 ? Tint.Fat : Tint.Berry, dried)));
        if (salted)
            for (int i = 0; i < 16; i++)
                l.Add(PC(3.6f + U(i, 6) * 8.8f, top + 0.05f, 5.8f + U(i, 7) * 4.4f, 0.2f, 0.12f, 0.2f, Hb(Tint.White), 0, U(i, 8) * 90, 0));
        return l;
    }

    /// <summary>Ein Stück Butter auf einem Blatt, vorn ist etwas abgeschnitten; gesalzen mit groben Körnern, Kräuterbutter grün gesprenkelt.</summary>
    private static List<ModelBox> ButterPat(ushort id)
    {
        var tint = id == MeadowItems.SaltButter ? Tint.SaltButter : id == MeadowItems.HerbButter ? Tint.HerbButter : Tint.Butter;
        float U(int i, int k) => (float)Hashing.Unit(9696 + id, i, k, 0);
        var l = new List<ModelBox>
        {
            PR(2.6f, 5.9f, 5.2f, 13.4f, 6.2f, 10.8f, Hb(Tint.DarkLeaf), 0, 8, 0, 8, 6, 8), PR(4, 5.95f, 4.3f, 12, 6.25f, 11.7f, Hb(Tint.DarkLeaf), 0, 8, 0, 8, 6, 8),
            PB(5.6f, 6.2f, 5.8f, 11.8f, 9.8f, 10.2f, Hb(tint)), PB(5.7f, 6.4f, 5.6f, 11.6f, 9.6f, 10.4f, Hb(tint)),
            PR(3.6f, 6.2f, 5.9f, 4.7f, 9.4f, 10.1f, Hb(tint), 0, 0, 58, 4.7f, 6.2f, 8), // die abgeschnittene Scheibe lehnt davor
        };
        if (tint != Tint.Butter)
            for (int i = 0; i < 16; i++)
                l.Add(i % 2 == 0
                    ? PC(6.2f + U(i, 0) * 5, 9.8f, 6.3f + U(i, 1) * 3.4f, 0.24f, 0.1f, 0.24f, Hb(tint == Tint.SaltButter ? Tint.White : Tint.Leaf), 0, U(i, 2) * 90, 0)
                    : PC(6.2f + U(i, 0) * 5, 6.8f + U(i, 1) * 2.4f, 10.4f, 0.24f, 0.24f, 0.1f, Hb(tint == Tint.SaltButter ? Tint.White : Tint.DarkLeaf)));
        return l;
    }

    /// <summary>
    /// Quader eines Werkzeugs, um (<paramref name="px"/>, <paramref name="py"/>) nach Z gedreht. Werkzeuge werden als Ganzes noch um den Ursprung geneigt
    /// (<see cref="Tool"/>), deshalb darf ihr Drehpunkt nur dort liegen: Der Quader wird entsprechend versetzt.
    /// </summary>
    private static ModelBox Swung(float x0, float y0, float z0, float x1, float y1, float z1, int tile, float turn, float px, float py)
    {
        var (s, c) = SinCos(turn);
        float dx = px * c + py * s - px, dy = -px * s + py * c - py;
        return new(x0 + dx, y0 + dy, z0, x1 + dx, y1 + dy, z1, tile, RotZ: turn);
    }

    /// <summary>Ein Bündel in der Hand: umgekehrt wie ein Strauß, die Stiele in der Faust, etwas größer als es hängt.</summary>
    private static List<ModelBox> BundleInHand(ushort id)
    {
        const float cx = 8, cy = 9.5f, k = 1.3f;
        return [.. MeadowForm(id)!.Select(b =>
        {
            float dx = 2 * (cx - b.Ox), dy = 2 * (cy - b.Oy);
            float X(float v) => cx + (v + dx - cx) * k;
            float Y(float v) => 8 + (v + dy - cy) * k;
            float Z(float v) => 8 + (v - 8) * k;
            return b with { X0 = X(b.X0), X1 = X(b.X1), Y0 = Y(b.Y0), Y1 = Y(b.Y1), Z0 = Z(b.Z0), Z1 = Z(b.Z1), Ox = X(b.Ox), Oy = Y(b.Oy), Oz = Z(b.Oz), RotZ = b.RotZ + 180 };
        })];
    }

    /// <summary>
    /// Brechstange, aufrecht wie die übrigen Werkzeuge: ein kantiger Schaft mit abgefasten Kanten, oben die Klaue im Bogen mit Spalt, unten die flache Schneide.
    /// </summary>
    private static List<ModelBox>? CrowbarBody(ushort id, bool tempered)
    {
        if (Crowbars.MetalOf(id) is not { } metal) return null;
        int body = ToolMaterials.SurfaceTile(metal), plain = ToolMaterials.EdgeTile(metal), edge = tempered ? HardTile(metal, 2) : plain; // angelassen ist nur die Klaue
        var l = new List<ModelBox>
        {
            PB(-0.62f, -11, -0.42f, 0.62f, 8.2f, 0.42f, body), PB(-0.42f, -11, -0.62f, 0.42f, 8.2f, 0.62f, body), // achtkantiger Schaft
            PB(-0.72f, -5.2f, -0.72f, 0.72f, -4.9f, 0.72f, plain), PB(-0.72f, -8.6f, -0.72f, 0.72f, -8.3f, 0.72f, plain), // Ringe um die Griffstelle
            Swung(-0.62f, 7.6f, -0.55f, 0.62f, 10.1f, 0.55f, body, -38, 0, 7.9f), // der Bogen zur Klaue
            Swung(0.9f, 9.1f, -0.6f, 3.3f, 10.3f, 0.6f, body, -12, 1.2f, 9.7f),
        };
        foreach (int s in (int[])[-1, 1]) // zwei Zinken mit Spalt, zur Spitze hin flacher
        {
            l.Add(Swung(2.9f, 8.75f, 0.14f * s + (s < 0 ? -0.62f : 0), 4.5f, 9.65f, 0.14f * s + (s < 0 ? 0 : 0.62f), body, -30, 3, 9.4f));
            l.Add(Swung(4.1f, 8.05f, 0.16f * s + (s < 0 ? -0.6f : 0), 5.5f, 8.6f, 0.16f * s + (s < 0 ? 0 : 0.6f), edge, -34, 4.2f, 8.4f));
        }
        l.Add(Swung(-0.75f, -12.6f, -0.4f, 0.75f, -10.6f, 0.4f, body, 22, 0, -10.9f)); // unten leicht abgewinkelt
        l.Add(Swung(-0.95f, -14, -0.2f, 0.95f, -12.5f, 0.2f, plain, 22, 0, -10.9f));
        return l;
    }

    /// <summary>Gebratenes, auf dem ein Rosmarinzweig und zerriebene Kräuter liegen.</summary>
    private static List<ModelBox> Garnished(List<ModelBox> roast)
    {
        // oben ist, wo in der Mitte die höchste Fläche liegt
        float top = roast.Where(b => b.X0 < 8.6f && b.X1 > 7.4f && b.Z0 < 8.6f && b.Z1 > 7.4f && b is { RotX: 0, RotZ: 0 }).Select(b => b.Y1).DefaultIfEmpty(roast.Max(b => b.Y1)).Max();
        roast.Add(PR(4.9f, top, 7.8f, 11.1f, top + 0.35f, 8.2f, Hb(Tint.Wood), 0, 28, 0, 8, top, 8));
        for (int i = 0; i < 11; i++)
        {
            float d = -2.6f + i * 0.52f, x = 8 + d * MathF.Cos(PfRad(28)), z = 8 - d * MathF.Sin(PfRad(28));
            foreach (int s in (int[])[-1, 1]) roast.Add(PR(x - 0.17f, top + 0.15f, z, x + 0.17f, top + 0.4f, z + 1.4f, Hb(i % 3 == 0 ? Tint.GreyLeaf : Tint.Needle), -14, 28 + s * 58 + (s < 0 ? 180 : 0), 0, x, top + 0.2f, z));
        }
        return roast;
    }
}
