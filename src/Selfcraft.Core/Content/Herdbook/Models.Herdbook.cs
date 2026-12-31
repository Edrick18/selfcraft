using System.Collections.Concurrent;
using System.Numerics;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Chemistry;
using Selfcraft.Core.Content.Herdbook;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Paket Herdbook: Felle und Eier in den Farben ihrer Rasse und die Trophäen. Eine Trophäe entsteht aus der Figur des Tiers: Jeder Quader von Kopf und Hals wird in
/// kleine Würfel geteilt, und jeder bekommt die Farbe, die das Fell dort hat (<see cref="HerdbookTiles.Palette"/>). So bleiben Maske, Streifen und Tupfen erhalten.
/// </summary>
public static partial class Models
{
    private static readonly ConcurrentDictionary<(ushort Id, int Mark), MeshData> HerdbookCache = new();

    /// <summary>Netz eines Eis, Fells oder einer Trophäe einer bestimmten Rasse; null, wenn das Stück aussieht wie immer.</summary>
    internal static MeshData? HerdbookItem(ItemStack s)
    {
        if (Trophies.Of(s) is not null) return HerdbookCache.GetOrAdd((s.Id, s.Extra), k =>
        {
            var m = new MeshData();
            Emit(m, TrophyForm(k.Id, k.Mark), -0.5f, -0.5f, -0.5f, 1, 0);
            return m;
        });
        return BreedMarks.Of(s) is null ? null : HerdbookCache.GetOrAdd((s.Id, s.Hue), k => Relayered(Item(k.Id), l => BreedTile(l, k.Id, (byte)k.Mark)));
    }

    /// <summary>Die Kachel eines Fells oder Eis in der Farbe seiner Rasse; die Fleischseite bleibt.</summary>
    private static int BreedTile(int tile, ushort id, byte mark)
    {
        if (BreedMarks.IsEgg(id)) return tile == FoodParts.Tile(FoodParts.EggShell) || tile == FoodParts.Tile(FoodParts.EggFertile) ? HerdbookTiles.Shell(mark, id == ItemIds.FertileEgg) : tile;
        int first = ContentPacks.Of(ContentId.Chemistry).FirstTile;
        return tile == MfTile(MaterialFormParts.HideFur) || tile == first + ChemistryTiles.SaltedFur || tile == first + ChemistryTiles.OiledFur || tile == first + ChemistryTiles.PeltFur ? HerdbookTiles.Fur(mark) : tile;
    }

    /// <summary>Quader eines Dings, das eine Rasse trägt, für alles, was aus Quadern gezeigt wird (Nest, Boden).</summary>
    internal static IEnumerable<ModelBox> InBreed(IEnumerable<ModelBox> boxes, ItemStack s) => BreedMarks.Of(s) is null ? boxes : boxes.Select(b => b with
    {
        Tile = BreedTile(b.Tile, s.Id, s.Hue), EndTile = b.EndTile < 0 ? b.EndTile : BreedTile(b.EndTile, s.Id, s.Hue), TopTile = b.TopTile < 0 ? b.TopTile : BreedTile(b.TopTile, s.Id, s.Hue),
    });

    // ---------------- Trophäen ----------------

    /// <summary>So groß wird die Trophäe im Feld von 16 Pixeln: kleine bleiben sichtbar kleiner als große.</summary>
    private static float BustSize(float blocks) => System.Math.Clamp(8.8f + 4.6f * blocks, 9.5f, 15.2f);

    /// <summary>Kantenlänge der Würfel in Pixeln, ungefähr.</summary>
    private const float BustCell = 0.72f;

    /// <summary>Die Trophäe, wie sie steht: die ausgestopfte auf einem Holzsockel, die rohe ohne; das Tier schaut nach −Z.</summary>
    internal static IReadOnlyList<ModelBox> TrophyForm(ushort id, int mark) => Bust(new ItemStack(id, 1, 0, mark), -1);

    /// <summary>An der Halterung, die in Richtung <paramref name="facing"/> hängt: Das Tier schaut in den Raum.</summary>
    private static ModelBox[] HungTrophy(ItemStack s, int facing) => Bust(s, facing);

    private static readonly ConcurrentDictionary<(ushort Id, int Mark, int Wall), ModelBox[]> Busts = new();

    private static ModelBox[] Bust(ItemStack s, int wall)
    {
        if (Busts.TryGetValue((s.Id, s.Extra, wall), out var known)) return known;
        if (Busts.Count > 160) Busts.Clear(); // nicht jede Trophäe an jeder Wand endlos behalten
        return Busts[(s.Id, s.Extra, wall)] = [.. BuildBust(s, wall)];
    }

    /// <summary>Quader von Kopf und Hals (vom Huhn alle) mit ihren Bildpunkten, in Blöcken und in der Größe des Tiers.</summary>
    private static List<(Vector3 At, Vector3 X, Vector3 Y, Vector3 Z, int First)> BustSolids(Figure figure, bool whole)
    {
        var solids = new List<(Vector3, Vector3, Vector3, Vector3, int)>();
        var p = figure.Positions;
        for (int i = 0; i + 24 <= p.Length; i += 24)
        {
            if (!whole && figure.Parts[i] is not (Joint.Neck or Joint.Head or Joint.Jaw or Joint.Eyes or Joint.EarLeft or Joint.EarRight or Joint.Beard)) continue;
            // sechs Flächen je Quader (FigureBuilder.Cuboid): −X, +X, −Y, +Y, −Z, +Z; ihre Ecken laufen erst längs der einen, dann der anderen Achse
            Vector3 Middle(int face) => (p[i + face * 4] + p[i + face * 4 + 2]) / 2;
            solids.Add(((Middle(0) + Middle(1)) / 2 * figure.Scale, (Middle(1) - Middle(0)) / 2 * figure.Scale, (Middle(3) - Middle(2)) / 2 * figure.Scale, (Middle(5) - Middle(4)) / 2 * figure.Scale, i));
        }
        return solids;
    }

    /// <summary>Farbe der Figur auf der Fläche <paramref name="face"/> eines Quaders in einem Ausschnitt von (u0, v0) bis (u1, v1), 0 bis 1.</summary>
    private static Vector3 Painted(Figure f, int first, int face, float u0, float v0, float u1, float v1)
    {
        var (a, b, d) = (f.Uv[first + face * 4], f.Uv[first + face * 4 + 1], f.Uv[first + face * 4 + 3]);
        var sum = Vector3.Zero;
        const int n = 2;
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                float u = u0 + (u1 - u0) * (i + 0.5f) / n, v = v0 + (v1 - v0) * (j + 0.5f) / n;
                var at = a + (b - a) * u + (d - a) * v;
                int o = (System.Math.Clamp((int)(at.Y * f.TextureHeight), 0, f.TextureHeight - 1) * f.TextureWidth + System.Math.Clamp((int)(at.X * f.TextureWidth), 0, f.TextureWidth - 1)) * 3;
                sum += new Vector3(f.Pixels[o], f.Pixels[o + 1], f.Pixels[o + 2]) / 255;
            }
        return sum / (n * n);
    }

    /// <param name="wall">Richtung der Halterung, −1 frei stehend.</param>
    private static List<ModelBox> BuildBust(ItemStack s, int wall)
    {
        var (kind, breed, variant) = Trophies.Of(s) ?? (EntityKind.Raccoon, (byte)0, Livestock.Male);
        bool whole = Trophies.IsWhole(kind), raw = s.Id == Trophies.Raw;
        var figure = AnimalFigures.Of(kind, variant, breed)!;
        var solids = BustSolids(figure, whole);
        Vector3 low = new(float.MaxValue), high = new(float.MinValue);
        foreach (var (at, x, y, z, _) in solids)
        {
            var half = Vector3.Abs(x) + Vector3.Abs(y) + Vector3.Abs(z);
            (low, high) = (Vector3.Min(low, at - half), Vector3.Max(high, at + half));
        }
        var size = high - low;
        var middle = (low + high) / 2;
        float widest = System.Math.Max(size.X, System.Math.Max(size.Y, size.Z)), k = BustSize(widest) / widest;
        float foot = wall >= 0 ? 8 - size.Y * k / 2 : raw ? 0 : 1.6f;
        Vector3 To(Vector3 p) => wall < 0 ? new(8 + (p.X - middle.X) * k, foot + (p.Y - low.Y) * k, 8 + (p.Z - middle.Z) * k)
            : new(8 - (p.X - middle.X) * k, foot + (p.Y - low.Y) * k, TrophyBoard + 0.05f + (high.Z - p.Z) * k);
        Vector3 Round(Vector3 p)
        {
            if (wall <= 0) return p;
            var (x, z, _, _) = Anvils.TurnRect(wall, p.X, p.Z, p.X, p.Z);
            return new(x, p.Y, z);
        }

        // erst die ganzen Quader, gegen Flimmern auseinandergerückt (um die Blockmitte, wie das Ding in der Hand rechnet), dann jeder in Würfel zerlegt
        var rough = new List<ModelBox>();
        foreach (var (at, x, y, z, _) in solids)
        {
            var o = Round(To(at));
            Vector3 Edge(Vector3 v) => Round(To(at + v)) - o;
            rough.Add(Turned(o - new Vector3(8), Edge(x), Edge(y), Edge(z), 0));
        }
        AddStand(rough);
        var parts = Spread(rough).Select(b => b with
        {
            X0 = b.X0 + 8, Y0 = b.Y0 + 8, Z0 = b.Z0 + 8, X1 = b.X1 + 8, Y1 = b.Y1 + 8, Z1 = b.Z1 + 8, Ox = b.Ox + 8, Oy = b.Oy + 8, Oz = b.Oz + 8,
        }).ToArray();

        var list = new List<ModelBox>();
        for (int part = 0; part < solids.Count; part++)
        {
            var (at, x, y, z, first) = solids[part];
            var box = parts[part];
            bool mirrored = Vector3.Dot(Vector3.Cross(x, y), z) < 0; // dann läuft die Tiefe des Quaders andersherum (Turned)
            int Cells(Vector3 axis) => System.Math.Clamp((int)System.MathF.Round(2 * axis.Length() * k / BustCell), 1, 9);
            int nx = Cells(x), ny = Cells(y), nz = Cells(z);
            int Tone(int a, int b, int c)
            {
                float u0 = (float)a / nx, u1 = (a + 1f) / nx, v0 = (float)b / ny, v1 = (b + 1f) / ny, w0 = (float)c / nz, w1 = (c + 1f) / nz;
                var sum = Vector3.Zero;
                float weight = 0;
                void Face(bool outside, int face, float s0, float t0, float s1, float t1, float counts)
                {
                    if (!outside) return;
                    sum += Painted(figure, first, face, s0, t0, s1, t1) * counts;
                    weight += counts;
                }
                // die größeren Flächen zählen mehr: Eine Kante soll aussehen wie die Seite, zu der sie gehört
                float ax = y.Length() * z.Length(), ay = x.Length() * z.Length(), az = x.Length() * y.Length();
                Face(a == 0, 0, v0, w0, v1, w1, ax);
                Face(a == nx - 1, 1, v0, w0, v1, w1, ax);
                Face(b == 0, 2, u0, w0, u1, w1, ay);
                Face(b == ny - 1, 3, u0, w0, u1, w1, ay);
                Face(c == 0, 4, u0, v0, u1, v1, az);
                Face(c == nz - 1, 5, u0, v0, u1, v1, az);
                return weight == 0 ? -1 : HerdbookTiles.Nearest(sum / weight);
            }
            for (int c = 0; c < nz; c++)
                for (int b = 0; b < ny; b++)
                    for (int a = 0; a < nx;)
                    {
                        int tile = Tone(a, b, c), end = a + 1;
                        if (tile < 0) { a++; continue; } // innen
                        while (end < nx && Tone(end, b, c) == tile) end++; // gleiche Nachbarn werden ein Quader
                        int depth = mirrored ? nz - 1 - c : c;
                        list.Add(box with
                        {
                            X0 = box.X0 + (box.X1 - box.X0) * a / nx, X1 = box.X0 + (box.X1 - box.X0) * end / nx, Y0 = box.Y0 + (box.Y1 - box.Y0) * b / ny, Y1 = box.Y0 + (box.Y1 - box.Y0) * (b + 1) / ny,
                            Z0 = box.Z0 + (box.Z1 - box.Z0) * depth / nz, Z1 = box.Z0 + (box.Z1 - box.Z0) * (depth + 1) / nz, Tile = tile,
                            // Flächen zum Nachbarwürfel sieht man nie
                            Hide = (b < ny - 1 ? HideUp : 0) | (b > 0 ? HideDown : 0) | (depth > 0 ? HideNorth : 0) | (depth < nz - 1 ? HideSouth : 0) | (a > 0 ? HideWest : 0) | (end < nx ? HideEast : 0),
                        });
                        a = end;
                    }
        }
        list.AddRange(parts[solids.Count..]);
        return list;

        // Sockel: ein gedrechseltes Brett, daran ein kurzer Pfosten in den Hals
        void AddStand(List<ModelBox> into)
        {
            var neck = solids.Where(q => whole ? figure.Parts[q.First] is Joint.BackLeftFoot or Joint.BackRightFoot : figure.Parts[q.First] == Joint.Neck).ToList();
            if (neck.Count == 0) neck = solids;
            var under = To(neck.OrderBy(q => q.At.Y).First().At);
            if (wall >= 0 || raw) return;
            int dark = DecoPack.TrophyTile(DecoPack.TrophyWoodDark), mid = DecoPack.TrophyTile(DecoPack.TrophyWoodMid);
            float zc = System.Math.Clamp(whole ? 8 : under.Z, 4.4f, 11.6f) - 8, r = whole ? 3.6f : 3.4f;
            into.Add(new(-r, -8, zc - r + 0.5f, r, -7.2f, zc + r - 0.5f, dark));
            into.Add(new(-r + 0.5f, -8, zc - r, r - 0.5f, -7.25f, zc + r, dark));
            into.Add(new(-r + 0.8f, -7.3f, zc - r + 0.8f, r - 0.8f, -6.35f, zc + r - 0.8f, mid));
            if (!whole) into.Add(new(-1.1f, -6.5f, zc - 1.1f, 1.1f, System.Math.Max(2.4f, under.Y) - 8, zc + 1.1f, mid));
        }
    }
}
