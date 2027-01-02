using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Kleinkram des Pakets Handcraft in Hand, Fach und am Boden: Bratfische, Papyruswurzel, Lederbezug.</summary>
public static partial class Models
{
    private static IReadOnlyList<ModelBox>? HandGoods(ushort id) =>
        RoastFishes.Is(id) ? Separate(MfFit(RoastFishForm(id - HandIds.RoastFish), 10 + 1.8f * (id - HandIds.RoastFish)))
        : id == HandIds.PapyrusRoot ? Separate(MfFit(PapyrusRootForm(), 13.5f))
        : id == HandIds.LeatherCover ? Separate(LeatherRollForm())
        : id is HandIds.HornPane or HandIds.BullseyePane or HandIds.InsulatedPane ? Separate(WindowPaneForm(id)) : null; // Models.Windows.cs

    private static int HandTile(int k) => HandcraftPack.Tile(k);

    /// <summary>
    /// Ein ganzer Bratfisch, der Kopf nach links: Der Leib ist aus Scheiben gebaut, jede aus einem hohen und einem breiten Quader, damit er rund wirkt. Die Haut ist
    /// quer eingeschnitten und dort aufgeplatzt, man sieht das weiße Fleisch; Flossen und Schwanz sind dunkel geröstet. Kleine Fische sind schlank, große gedrungen.
    /// </summary>
    private static List<ModelBox> RoastFishForm(int size)
    {
        int skin = HandTile(HandcraftPack.TileFish), fin = HandTile(HandcraftPack.TileFishFin), flesh = FishTile(FishFried), bone = FishTile(FishBone);
        float fat = 0.86f + size * 0.09f;
        var l = new List<ModelBox>();
        // von der Nase bis zum Schwanzstiel: Vorderkante, halbe Höhe, halbe Dicke, Mitte
        (float X, float H, float T, float Y)[] cut =
        [
            (-7.6f, 0.75f, 0.5f, -0.25f), (-6.9f, 1.25f, 0.8f, -0.15f), (-6, 1.75f, 1.05f, 0), (-4.7f, 2.2f, 1.3f, 0.05f), (-3, 2.45f, 1.42f, 0.05f), (-1.2f, 2.45f, 1.4f, 0.05f),
            (0.6f, 2.25f, 1.25f, 0), (2.2f, 1.85f, 1, 0), (3.6f, 1.4f, 0.75f, 0), (4.8f, 0.95f, 0.5f, 0.05f), (5.9f, 0, 0, 0),
        ];
        for (int i = 0; i + 1 < cut.Length; i++)
        {
            var (x, h, t, y) = cut[i];
            float to = cut[i + 1].X, hh = h * fat;
            l.Add(MfB(x, y - hh, -t * 0.55f, to, y + hh, t * 0.55f, skin));
            l.Add(MfB(x + 0.02f, y - hh * 0.72f, -t * 0.88f, to - 0.02f, y + hh * 0.72f, t * 0.88f, skin));
            l.Add(MfB(x + 0.04f, y - hh * 0.4f, -t, to - 0.04f, y + hh * 0.4f, t, skin));
        }
        // drei Einschnitte je Seite, schräg: innen Fleisch, der Rand der Haut steht dunkel ab
        for (int i = 0; i < 3; i++)
            foreach (int side in (int[])[-1, 1])
            {
                float x = -2.9f + i * 2.1f, t = (1.42f - i * 0.16f) * side, h = (1.55f - i * 0.22f) * fat;
                float a = MathF.Min(t, t + 0.14f * side), b = MathF.Max(t, t + 0.14f * side);
                l.Add(MfR(x - 0.3f, -h, a, x + 0.3f, h, b, flesh, 0, 0, -22, x, 0, 0));
                l.Add(MfR(x + 0.3f, -h * 0.94f, a - 0.04f, x + 0.48f, h * 0.94f, b + 0.04f, fin, 0, 0, -22, x, 0, 0));
            }
        foreach (int side in (int[])[-1, 1])
        {
            float Z(float z) => z * side;
            void Face(float x0, float y0, float x1, float y1, float near, float far, int tile) => l.Add(MfB(x0, y0, MathF.Min(Z(near), Z(far)), x1, y1, MathF.Max(Z(near), Z(far)), tile));
            Face(-6.55f, 0.35f, -5.85f, 1.05f, 0.7f, 1.16f, bone); // das Auge ist beim Garen weiß geworden
            Face(-6.35f, 0.55f, -6.05f, 0.85f, 1.1f, 1.22f, fin);
            Face(-4.95f, -1.35f * fat, -4.7f, 1.4f * fat, 0.9f, 1.4f, fin); // Kiemendeckel
            l.Add(MfR(-4.4f, -0.85f, MathF.Min(Z(1.3f), Z(1.55f)), -2.7f, -0.05f, MathF.Max(Z(1.3f), Z(1.55f)), fin, 0, 0, -24, -4.4f, -0.4f, 0)); // Brustflosse
        }
        l.Add(MfB(-7.75f, -0.62f, -0.35f, -6.7f, -0.42f, 0.35f, fin)); // Maul
        // Rückenflosse in Strahlen, dahinter eine kleine; Bauch- und Afterflosse
        for (int i = 0; i < 6; i++)
        {
            float x = -3.4f + i * 0.85f, high = i switch { 0 => 1, 1 => 1.45f, 2 => 1.4f, 3 => 1.2f, 4 => 0.95f, _ => 0.6f }, foot = 2.1f * fat - i * 0.06f;
            l.Add(MfR(x, foot, -0.14f, x + 0.7f, foot + high, 0.14f, fin, 0, 0, -18, x, foot, 0));
        }
        l.Add(MfR(3.2f, 1.1f * fat, -0.12f, 4.2f, 1.1f * fat + 0.8f, 0.12f, fin, 0, 0, -26, 3.2f, 1.1f * fat, 0));
        l.Add(MfR(-2.4f, -2.3f * fat - 0.8f, -0.12f, -1.2f, -2.2f * fat, 0.12f, fin, 0, 0, 22, -2.4f, -2.3f * fat, 0));
        l.Add(MfR(1.5f, -1.85f * fat - 0.75f, -0.12f, 3, -1.6f * fat, 0.12f, fin, 0, 0, 20, 1.5f, -1.8f * fat, 0));
        // Schwanzflosse: zwei Lappen aus je drei Strahlen, an den Spitzen verkohlt und kürzer
        foreach (int up in (int[])[-1, 1])
            for (int i = 0; i < 3; i++)
                l.Add(MfR(5.6f, -0.32f, -0.16f + i * 0.02f, 8.4f - i * 0.55f, 0.32f, 0.16f - i * 0.02f, i == 0 ? skin : fin, 0, 0, up * (36 - i * 13), 5.7f, 0, 0));
        return l;
    }

    /// <summary>
    /// Papyruswurzel: ein gedrungener, knotiger Wurzelstock mit Blattnarben, an der Seite ein abgebrochener Ast mit hellem Kern, oben die Stümpfe zweier Halme und unten ein Bart
    /// aus Fasern. So verwechselt man sie nicht mit der langen, glatten Rohrkolbenwurzel.
    /// </summary>
    private static List<ModelBox> PapyrusRootForm()
    {
        int skin = HandTile(HandcraftPack.TileRoot), cut = HandTile(HandcraftPack.TileRootCut), reed = StuffParts.Tile(StuffParts.ReedStub), pith = StuffParts.Tile(StuffParts.ReedCut);
        var l = new List<ModelBox>();
        (float X, float R, float Y)[] lump = [(-6, 1.3f, 0), (-4.6f, 1.9f, 0.15f), (-2.5f, 2.3f, 0.35f), (-0.2f, 2.05f, 0.1f), (1.9f, 2.4f, 0.3f), (4.1f, 1.8f, 0.1f), (5.9f, 0, 0)];
        for (int i = 0; i + 1 < lump.Length; i++)
        {
            var (x, r, y) = lump[i];
            float to = lump[i + 1].X;
            for (int k = 0; k < 2; k++) // zwei Quader über Kreuz: achteckig
                l.Add(MfR(x, y - r, -r * 0.96f, to, y + r, r * 0.96f, skin, i * 17 + k * 45, 0, 0, x, y, 0, i is 0 or 5 ? cut : -1));
            if (i > 0) l.Add(MfR(x - 0.18f, y - r * 1.06f, -r * 1.06f, x + 0.22f, y + r * 1.06f, r * 1.06f, skin, i * 17 + 22, 0, 0, x, y, 0)); // Blattnarbe
        }
        // Seitenast, abgebrochen
        l.Add(MfR(1.4f, -1, 1.4f, 3.4f, 1, 4.6f, skin, 0, 24, 0, 2.4f, 0, 1.4f));
        l.Add(MfR(1.65f, -0.75f, 4.5f, 3.15f, 0.75f, 4.85f, cut, 0, 24, 0, 2.4f, 0, 1.4f));
        // Halmstümpfe: dreikantig wie beim Papyrus, oben das weiße Mark
        foreach (var (x, z, high, lean) in ((float, float, float, float)[])[(-2.9f, 0.3f, 3.6f, 9), (0.6f, -0.5f, 2.6f, -12)])
            for (int k = 0; k < 2; k++)
                l.Add(MfR(x - 0.75f, 1.6f, z - 0.6f, x + 0.75f, 2.1f + high - k * 0.05f, z + 0.6f, reed, 0, k * 60, lean, x, 1.6f, z, -1, pith));
        // Wurzelbart
        for (int i = 0; i < 16; i++)
        {
            float x = -5.2f + i * 0.68f + Hash(i, 1) * 0.5f, z = (Hash(i, 2) - 0.5f) * 2.8f, tall = 1.4f + Hash(i, 3) * 2.2f, w = 0.12f + Hash(i, 4) * 0.08f;
            float leanX = (Hash(i, 5) - 0.5f) * 50, leanZ = (Hash(i, 6) - 0.5f) * 40;
            l.Add(MfR(x - w, -1.4f - tall, z - w, x + w, -1.2f, z + w, skin, leanX, 0, leanZ, x, -1.3f, z));
            if (i % 3 == 0) l.Add(MfR(x - w * 0.8f, -1.9f - tall, z - w * 0.8f, x + w * 0.8f, -0.9f - tall * 0.6f, z + w * 0.8f, skin, leanX - 34, 0, leanZ + 22, x, -1 - tall * 0.7f, z));
        }
        return l;

        static float Hash(int i, int k) => (float)Gen.Hashing.Unit(16240, i, k, 0);
    }

    /// <summary>Lederbezug: eine halb ausgerollte Bahn aus genähten Feldern, mit einem Riemen und einer Schnalle gebunden.</summary>
    private static List<ModelBox> LeatherRollForm()
    {
        int face = HandTile(HandcraftPack.TileLeather), back = BlockRegistry.TileLeather, strap = BagBlocks.TileStrap;
        var l = new List<ModelBox>();
        const float y = 4.1f, z = 5.6f, r = 2.7f;
        for (int k = 0; k < 4; k++) // die Rolle: vier Quader über Kreuz
            l.Add(MfR(1.6f, y - r, z - r * 0.42f, 14.4f, y + r, z + r * 0.42f, face, k * 45, 0, 0, 8, y, z, back));
        // Windung an den Enden: je ein dunkler Ring und der eingeschlagene Kern
        foreach (float x in (float[])[1.45f, 14.25f])
            for (int k = 0; k < 4; k++)
            {
                l.Add(MfR(x, y - 1.9f, z - 0.8f, x + 0.3f, y + 1.9f, z + 0.8f, face, k * 45, 0, 0, 8, y, z));
                l.Add(MfR(x - 0.06f, y - 1.1f, z - 0.46f, x + 0.36f, y + 1.1f, z + 0.46f, back, k * 45, 0, 0, 8, y, z));
            }
        // die lose Bahn liegt davor und wellt sich an der Kante
        l.Add(new(1.65f, 1.05f, 6.4f, 14.35f, 1.6f, 10.4f, face));
        l.Add(MfR(1.7f, 1.02f, 10.3f, 14.3f, 1.55f, 13, face, -5, 0, 0, 8, 1.05f, 10.3f));
        l.Add(MfR(1.75f, 1.25f, 12.8f, 14.25f, 1.78f, 14.4f, face, -16, 0, 0, 8, 1.3f, 12.8f));
        // zwei Riemen um die Rolle
        foreach (float x in (float[])[4, 11])
        {
            for (int k = 0; k < 4; k++) l.Add(MfR(x - 0.5f, y - r - 0.14f, z - r * 0.44f, x + 0.5f, y + r + 0.14f, z + r * 0.44f, strap, k * 45, 0, 0, 8, y, z));
            l.Add(new(x - 0.75f, y + r + 0.05f, z - 0.6f, x + 0.75f, y + r + 0.4f, z + 0.6f, BagBlocks.TileBrass));
        }
        return l;
    }
}
