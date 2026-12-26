using System.Numerics;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Welche Zeichnung ein Kranz zeigt: aufrechter Busch, niedriger Zweig (eine halbe Kachel hoch), überhängende Ranke, Jungstrauch oder Steckling.</summary>
public enum BushPart : byte { Upright, Spray, Bough, Young, Cutting }

/// <summary>
/// Ein Kranz gleicher Flächen eines Strauchs: <paramref name="Count"/> Stück um die Mitte, <paramref name="Out"/> daneben und <paramref name="Base"/> über dem Boden (Blöcke),
/// um <paramref name="Tilt"/> Grad nach außen geneigt, über 90 hängen sie wieder nach unten. Ranken stehen in Richtung nach außen, alle anderen Flächen quer dazu.
/// <paramref name="Cut"/> Bildpunkte fehlen unten: So bleibt der äußere Kranz niedriger als die Mitte. Von allen bleiben <paramref name="Far"/> in der Ferne und
/// <paramref name="Bare"/> im Winter, wenn man durch die Zweige hindurchsieht.
/// </summary>
public readonly record struct BushRing(int Count, float Out, float Base, float Tilt, BushPart Part, int Far = 0, int Bare = 0, int Cut = 0);

/// <summary>So viel Platz hat ein Strauch von der Mitte seines Blocks nach allen Seiten (Blöcke), und in welche Ecken er nicht ragen darf (Bit 0: +x, Bit 1: +z).</summary>
public readonly record struct BushRoom(float West, float East, float North, float South, float Above, int Corners)
{
    public static readonly BushRoom Open = new(9, 9, 9, 9, 9, 0);
}

/// <summary>
/// Beerensträucher (<see cref="BerryBushes"/>): große Flächen mit losem Laub, die sich um die Mitte kreuzen und verschieden weit nach außen neigen. Zweige, Blätter und Früchte sind
/// auf dieselbe Kachel gemalt (<see cref="BerryTiles"/>), keine Fläche liegt auf einer anderen. Ein Bildpunkt misst überall 1/32 Block.
/// </summary>
public static partial class ChunkMesher
{
    /// <summary>Wie stark ein Strauch im Wind schwingt: Holz ist steifer als Gras.</summary>
    public const float BushWind = 0.3f;

    /// <summary>So viele der Flächen tragen je Zustand (karg bis üppig) Blüten oder Früchte. Der karge Strauch trägt nichts, blüht aber ein wenig.</summary>
    public static readonly float[] BushBears = [0, 0.34f, 0.67f, 1];
    private const float BarrenBlossoms = 0.12f;

    // Von innen nach außen: die hohe Mitte, ein niedrigerer Kranz, ein weit geneigter; darüber hängt ein Dach nach außen, unten liegen Zweige um den Fuß
    private static readonly BushRing[] Round = [new(5, 0.05f, 0.08f, 8, BushPart.Upright, 3, 3), new(6, 0.17f, 0, 20, BushPart.Upright, 4, 4, 5), new(5, 0.18f, 0, 36, BushPart.Upright, 0, 0, 11), new(4, 0, 0.96f, 136, BushPart.Spray, 2),
        new(4, 0.05f, 0.3f, 121, BushPart.Spray)];
    private static readonly BushRing[] Dense = [new(5, 0.06f, 0, 10, BushPart.Upright, 3, 3, 5), new(6, 0.17f, 0, 23, BushPart.Upright, 4, 4, 9), new(5, 0.2f, 0, 41, BushPart.Upright, 0, 0, 14), new(4, 0, 0.8f, 132, BushPart.Spray, 2),
        new(4, 0.08f, 0.3f, 121, BushPart.Spray)];
    private static readonly BushRing[] Globe = [new(5, 0.05f, 0.18f, 9, BushPart.Upright, 3, 3), new(6, 0.17f, 0.06f, 19, BushPart.Upright, 4, 4, 3), new(5, 0.2f, 0.04f, 35, BushPart.Upright, 0, 0, 10), new(4, 0, 1.08f, 134, BushPart.Spray, 2),
        new(4, 0.05f, 0.28f, 121, BushPart.Spray)];
    private static readonly BushRing[] Vase = [new(5, 0.08f, 0, 15, BushPart.Upright, 3, 3, 1), new(6, 0.13f, 0, 27, BushPart.Upright, 4, 4, 4), new(5, 0.12f, 0, 44, BushPart.Upright, 0, 0, 10), new(4, 0.05f, 0.86f, 124, BushPart.Spray, 2),
        new(4, 0.02f, 0.3f, 118, BushPart.Spray)];
    private static readonly BushRing[] Rods = [new(5, 0.05f, 0.22f, 7, BushPart.Upright, 3, 3), new(6, 0.18f, 0, 17, BushPart.Upright, 4, 4, 3), new(5, 0.23f, 0, 33, BushPart.Upright, 0, 0, 10), new(4, 0, 1.1f, 138, BushPart.Spray, 2),
        new(4, 0.06f, 0.3f, 122, BushPart.Spray)];
    private static readonly BushRing[] Bramble = [new(5, 0.08f, 0.33f, 13, BushPart.Upright, 3, 3), new(6, 0.22f, 0.14f, 21, BushPart.Upright, 4, 4), new(7, 0.32f, 0.3f, 30, BushPart.Upright, 3, 0, 4), new(9, -0.04f, 0.3f, 0, BushPart.Bough, 3, 5),
        new(5, 0.1f, 1.24f, 130, BushPart.Spray, 2), new(8, 0.42f, 0.36f, 118, BushPart.Spray)];
    private static readonly BushRing[] Fountain = [new(5, 0.05f, 0.46f, 8, BushPart.Upright, 3, 3), new(6, 0.18f, 0, 13, BushPart.Upright, 4, 4), new(6, 0.24f, 0.4f, 20, BushPart.Upright, 0, 0, 3), new(12, -0.04f, 0.42f, 0, BushPart.Bough, 5, 7),
        new(5, 0.03f, 1.14f, 120, BushPart.Spray, 2), new(6, 0.3f, 0.34f, 118, BushPart.Spray)];
    private static readonly BushRing[] Creeping = [new(5, 0.03f, 0.02f, 13, BushPart.Spray, 2, 2), new(6, 0.14f, 0.02f, 37, BushPart.Spray, 3, 4), new(8, 0.14f, 0.21f, 104, BushPart.Spray, 5, 5)];
    private static readonly BushRing[] Rosette = [new(7, 0.1f, 0.01f, 60, BushPart.Spray, 4, 7, 1), new(5, 0.06f, 0.01f, 37, BushPart.Spray, 2, 2, 2), new(4, 0.03f, 0.01f, 14, BushPart.Spray, 2, 0, 4)];
    private static readonly BushRing[] Stems = [new(6, 0.07f, 0.02f, 63, BushPart.Spray, 3, 6, 2), new(5, 0.12f, 0.03f, 27, BushPart.Spray, 3, 3), new(5, 0.05f, 0.04f, 7, BushPart.Spray, 2, 2)];
    private static readonly BushRing[] Sapling = [new(4, 0.03f, 0, 15, BushPart.Young, 2), new(3, 0.01f, 0.04f, 6, BushPart.Young, 2), new(3, 0.02f, 0.02f, 36, BushPart.Young)];
    private static readonly BushRing[] Sprout = [new(4, 0.05f, 0, 34, BushPart.Young, 2, 0, 5), new(3, 0.02f, 0, 14, BushPart.Young, 2, 0, 4)];
    private static readonly BushRing[] Stick = [new(3, 0.01f, 0, 6, BushPart.Cutting, 2)];

    /// <summary>Ausgewachsen, in der Reihenfolge von <see cref="BerryBushes.Kinds"/>: Heidel-, Moos-, Erd-, Molte-, Brom- und Himbeere, Schwarze, Rote und Weiße Johannisbeere, Schönfrucht.</summary>
    private static readonly BushRing[][] Grown = [Dense, Creeping, Rosette, Stems, Bramble, Rods, Round, Globe, Vase, Fountain];

    /// <summary>Wuchs der Art in dieser Stufe.</summary>
    public static BushRing[] Growth(BerryKind kind, BushStage stage) => stage switch
    {
        BushStage.Cutting => Stick,
        BushStage.Young => kind.Size == BushSize.Low ? Sprout : Sapling,
        _ => Grown[kind.Index],
    };

    private static void AddBush(MeshData m, LightRegion region, int x, int y, int z, ushort id, ChunkPos pos, bool far)
    {
        var (sky, block) = OwnLight(region, x, y, z);
        // Neben Wänden und Stufen und unter einem Vorsprung wächst er nur bis dorthin, nicht in den Stein
        bool Wall(int dx, int dy, int dz) => region.Blocks[I(x + dx, y + dy, z + dz)] is var n && (BlockRegistry.IsOpaque(n) || BlockRegistry.IsSolid(n));
        const float tight = 0.48f;
        var room = new BushRoom(Wall(-1, 0, 0) ? tight : 9, Wall(1, 0, 0) ? tight : 9, Wall(0, 0, -1) ? tight : 9, Wall(0, 0, 1) ? tight : 9, Wall(0, 1, 0) ? 0.97f : 9,
            (Wall(-1, 0, -1) ? 1 : 0) | (Wall(1, 0, -1) ? 2 : 0) | (Wall(-1, 0, 1) ? 4 : 0) | (Wall(1, 0, 1) ? 8 : 0));
        Bush(m, id, x, y, z, pos.X * S + x, pos.Y * S + y, pos.Z * S + z, sky, block, room, far);
    }

    /// <summary>
    /// Baut einen Strauch mit dem Fuß in der Mitte des Blocks (<paramref name="ox"/>, <paramref name="oy"/>, <paramref name="oz"/>); gewürfelt wird nach der Stelle in der Welt,
    /// darum sieht er in jeder Stufe gleich gewachsen aus.
    /// </summary>
    public static void Bush(MeshData m, ushort id, float ox, float oy, float oz, int wx, int wy, int wz, float sky, float block, BushRoom room, bool far)
    {
        var (kind, stage, health) = BerryBushes.Read(id);
        if (kind is null) return;
        float R(int j) => (float)Gen.Hashing.Unit(0xbe44, wx * 256 + j, wy, wz);
        var rings = Growth(kind, stage);
        var (wide, high) = Reach(rings);
        float start = R(2) * MathF.Tau, sx = (R(3) - 0.5f) * 0.12f, sz = (R(4) - 0.5f) * 0.12f;
        // Wo eine Wand steht, rückt er ein Stück von ihr ab; was noch darüber hinausreicht, legt sich an sie an
        if (room.West < wide || room.East < wide) sx = room.West < room.East ? 0.12f : room.East < room.West ? -0.12f : 0;
        if (room.North < wide || room.South < wide) sz = room.North < room.South ? 0.12f : room.South < room.North ? -0.12f : 0;
        float west = System.Math.Min(1, (room.West + sx) / wide), east = System.Math.Min(1, (room.East - sx) / wide), north = System.Math.Min(1, (room.North + sz) / wide), south = System.Math.Min(1, (room.South - sz) / wide);
        float squat = System.Math.Min(1, room.Above / high);
        float bears = stage is not (BushStage.Blossom or BushStage.Ripening or BushStage.Ripe) ? 0 : stage == BushStage.Blossom && health == BushHealth.Barren ? BarrenBlossoms : BushBears[(int)health];
        var full = stage switch { BushStage.Blossom => BushCoat.Blossom, BushStage.Ripening => BushCoat.Unripe, _ => BushCoat.Ripe };
        const float dot = 1f / TextureAtlas.TileSize;
        System.Span<float> c = stackalloc float[12], uv = stackalloc float[8];
        System.Span<Vector3> at = stackalloc Vector3[4];
        int card = 0;
        for (int r = 0; r < rings.Length; r++)
        {
            var ring = rings[r];
            float turn = start + r * 0.61f * MathF.Tau;
            for (int k = 0; k < ring.Count; k++)
            {
                int j = 8 + card++ * 5;
                int kept = System.Math.Min(far ? ring.Far : ring.Count, stage == BushStage.Dormant ? ring.Bare : ring.Count);
                if (k * kept % ring.Count >= kept) continue; // die übrigen verteilen sich gleichmäßig um die Mitte
                float angle = turn + (k + (R(j) - 0.5f) * 0.6f) * MathF.Tau / ring.Count, tilt = (ring.Tilt + (R(j + 1) - 0.5f) * (ring.Tilt > 90 ? 26 : 14)) * MathF.PI / 180;
                var away = new Vector3(MathF.Cos(angle), 0, MathF.Sin(angle));
                if (ring.Part == BushPart.Bough && System.Math.Min(away.X < 0 ? 1 + away.X * (west - 1) * -1 : 1 + away.X * (east - 1), away.Z < 0 ? 1 + away.Z * (north - 1) * -1 : 1 + away.Z * (south - 1)) < 0.75f) continue; // keine Ranke gegen eine Wand
                var across = new Vector3(-away.Z, 0, away.X);
                bool mirror = R(j + 2) < 0.5f;
                // Ausschnitt der Kachel: Breite und Höhe in Bildpunkten, linke obere Ecke
                int pick = (int)(R(j + 3) * 2) & 1;
                var (tile, u0, v0, w, h) = Picture(kind, ring.Part, pick, Frac(card * 0.618034f + R(5)) < bears ? full : stage == BushStage.Dormant ? BushCoat.Bare : BushCoat.Leaves, card);
                h -= System.Math.Max(0, ring.Cut == 0 ? 0 : ring.Cut + (int)(R(j + 4) * 5) - 2); // nie höher als die Kachel
                Vector3 right, up, foot;
                if (ring.Part == BushPart.Bough)
                {
                    // steht nach außen und dreht sich dabei leicht, damit man sie nie ganz von der Kante sieht
                    right = Vector3.Normalize(away + new Vector3(0, (R(j + 4) - 0.5f) * 0.3f, 0)) * (w * dot);
                    var lean = across * ((R(j + 1) - 0.5f) * 0.9f);
                    up = Vector3.Normalize(Vector3.UnitY - Vector3.Dot(Vector3.UnitY, right) / right.LengthSquared() * right + lean) * (h * dot);
                    foot = away * ring.Out + new Vector3(0, ring.Base, 0);
                    mirror = false;
                }
                else
                {
                    right = across * (w * dot);
                    up = (away * MathF.Sin(tilt) + new Vector3(0, MathF.Cos(tilt), 0)) * (h * dot);
                    foot = away * ring.Out + new Vector3(0, ring.Base * (0.92f + 0.16f * R(j + 4)), 0) + across * ((R(j + 4) - 0.5f) * 0.12f) - right / 2;
                }
                (at[0], at[1], at[2], at[3]) = (foot, foot + up, foot + up + right, foot + right);
                float a = mirror ? u0 + w : u0, b = mirror ? u0 : u0 + w;
                (uv[0], uv[1], uv[2], uv[3], uv[4], uv[5], uv[6], uv[7]) = (a * dot, (v0 + h) * dot, a * dot, v0 * dot, b * dot, v0 * dot, b * dot, (v0 + h) * dot);
                int first = m.VertexCount;
                for (int e = 0; e < 4; e++)
                {
                    var p = at[e];
                    p.Y = System.Math.Max(0.01f, p.Y * squat);
                    p.X *= p.X < 0 ? west : east;
                    p.Z *= p.Z < 0 ? north : south;
                    float px = p.X + sx, pz = p.Z + sz;
                    if (room.Corners != 0 && MathF.Abs(px) > 0.48f && MathF.Abs(pz) > 0.48f && (room.Corners >> ((px > 0 ? 1 : 0) + (pz > 0 ? 2 : 0)) & 1) == 1)
                        if (MathF.Abs(px) < MathF.Abs(pz)) px = MathF.CopySign(0.48f, px); else pz = MathF.CopySign(0.48f, pz);
                    (c[e * 3], c[e * 3 + 1], c[e * 3 + 2]) = (ox + 0.5f + px, oy + p.Y, oz + 0.5f + pz);
                }
                AddQuad(m, c, uv, 0, 1, 0, tile, true, 1, sky, block, twoSided: true);
                for (int e = 0; e < 4; e++)
                {
                    // Innen und unten liegt der Busch im eigenen Schatten; die Richtung zeigt von der Mitte nach außen, darum hat er eine Sonnen- und eine Schattenseite
                    var p = at[e];
                    float level = System.Math.Clamp(p.Y / high, 0, 1), rim = System.Math.Clamp(new Vector2(p.X, p.Z).Length() / wide, 0, 1);
                    m.Shades[first + e] = System.Math.Min(1, 0.5f + 0.34f * level + 0.26f * rim);
                    var n = Vector3.Normalize(new Vector3(p.X, 0, p.Z) / wide * 0.75f + new Vector3(0, 0.8f, 0));
                    (m.Normals[(first + e) * 3], m.Normals[(first + e) * 3 + 1], m.Normals[(first + e) * 3 + 2]) = (n.X, n.Y, n.Z);
                }
            }
        }
    }

    private static float Frac(float v) => v - MathF.Floor(v);

    /// <summary>So weit reicht ein Wuchs von der Mitte nach außen und nach oben.</summary>
    private static (float Wide, float High) Reach(BushRing[] rings)
    {
        float wide = 0.1f, high = 0.1f;
        foreach (var ring in rings)
        {
            // auch die Ecken einer Fläche quer zur Richtung nach außen, samt dem, was Neigung und Lage je Stelle schwanken
            float half = ring.Part == BushPart.Cutting ? 0.31f : 0.56f, tall = ring.Part switch { BushPart.Spray => 0.5f, BushPart.Young => BerryTiles.YoungRows / 32f, BushPart.Cutting => 0.4f, _ => 1 - System.Math.Max(0, ring.Cut - 2) / 32f }, tilt = ring.Tilt * MathF.PI / 180;
            float outer = ring.Out + tall * (ring.Tilt is > 77 and < 103 ? 1 : System.Math.Max(MathF.Sin(tilt - 0.13f), MathF.Sin(tilt + 0.13f)));
            wide = System.Math.Max(wide, ring.Part == BushPart.Bough ? ring.Out + 1 : MathF.Sqrt(outer * outer + half * half));
            high = System.Math.Max(high, ring.Base * 1.08f + tall * (ring.Part == BushPart.Bough ? 1.12f : MathF.Max(0, MathF.Cos(tilt - 0.13f))));
        }
        return (wide, high);
    }

    /// <summary>Kachel und Ausschnitt (linke obere Ecke, Breite, Höhe in Bildpunkten) für eine Fläche; <paramref name="pick"/> wählt eine von zwei Zeichnungen.</summary>
    private static (int Tile, int U, int V, int W, int H) Picture(BerryKind kind, BushPart part, int pick, BushCoat coat, int card)
    {
        const int size = TextureAtlas.TileSize, half = size / 2, young = BerryTiles.YoungRows;
        return part switch
        {
            BushPart.Young => (BerryTiles.Small(kind), 0, 0, size, young),
            BushPart.Cutting => (BerryTiles.Small(kind), pick * half, young, half, size - young),
            BushPart.Spray when kind.Size == BushSize.Low => (BerryTiles.Sheet(kind, card & 1, coat), 0, pick * half, size, half),
            BushPart.Spray => (BerryTiles.Sheet(kind, 2, coat), 0, pick * half, size, half),
            BushPart.Bough => (BerryTiles.Sheet(kind, 3, coat), 0, 0, size, size),
            _ => (BerryTiles.Sheet(kind, pick, coat), 0, 0, size, size),
        };
    }
}
