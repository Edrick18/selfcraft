using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Netze der Tiere und Monster (<see cref="AnimalFigures"/>), je Art, Variante und Rasse einmal gebaut und geteilt. Ihre Bilder liegen zusammen in
/// einem Sammelbild, damit alle ein Material haben.
/// </summary>
internal static class AnimalMeshes
{
    /// <summary>Netz, Gelenke und die Bindung dazwischen, schon in der Größe des Spiels.</summary>
    public sealed record Entry(Figure Figure, ArrayMesh Mesh, Skin Skin, float HalfWidth);

    private const int Width = 2048, Height = 3072; // in jeder Reihenfolge Platz für alle Arten und Varianten, dazu die Fische
    private static readonly Dictionary<(EntityKind, byte, byte), Entry?> Cache = new();
    private static Image? _sheet;
    private static ImageTexture? _texture;
    private static int _x, _y, _row;

    // Bauen dürfen der Haupt-Thread und die Vorbereitung im Hintergrund (Prepare), immer nur einer zugleich
    private static readonly object Gate = new();
    private static bool _stale, _preparing;

    public static Entry? Get(EntityKind kind, byte variant, byte breed = 0)
    {
        lock (Gate)
        {
            var entry = Made(kind, variant, breed, BlockMaterials.Animals);
            ShowSheet();
            return entry;
        }
    }

    private static Entry? Made(EntityKind kind, byte variant, byte breed, Material material)
    {
        if (Cache.TryGetValue((kind, variant, breed), out var entry)) return entry;
        // Männliche und weibliche Jungbären teilen eine Figur
        if (AnimalFigures.Of(kind, variant, breed) is { } figure) entry = Cache.Values.FirstOrDefault(e => ReferenceEquals(e?.Figure, figure)) ?? Build(figure, material);
        Cache[(kind, variant, breed)] = entry;
        return entry;
    }

    private static readonly Dictionary<(EntityKind, byte, byte), Entry?> Bald = new();
    private static readonly Dictionary<(EntityKind, byte, byte, byte), Entry?> Sprouts = new();

    /// <summary>Das Tier ohne sein Geweih (Content/Animals).</summary>
    public static Entry? WithoutAntlers(EntityKind kind, byte variant, byte breed)
    {
        if (!Selfcraft.Core.Content.Animals.AntlerGrowth.Grows(kind, breed, variant) && !Selfcraft.Core.Content.Wool.Fleece.Grows(kind, variant)) return Get(kind, variant, breed);
        if (!Bald.TryGetValue((kind, variant, breed), out var entry))
            Bald[(kind, variant, breed)] = entry = AnimalFigures.WithoutAntlers(kind, variant, breed) is { } figure ? Build(figure) : null;
        return entry;
    }

    /// <summary>Das wachsende Geweih dazu, an denselben Gelenken; null, wenn keines zu sehen ist.</summary>
    public static Entry? Antlers(EntityKind kind, byte variant, byte breed, byte stage)
    {
        if (!Sprouts.TryGetValue((kind, variant, breed, stage), out var entry))
            Sprouts[(kind, variant, breed, stage)] = entry = AnimalFigures.AntlersFor(kind, variant, breed, stage) is { } figure ? Build(figure) : null;
        return entry;
    }

    private static readonly Dictionary<FishKind, Entry> Fish = new();

    public static Entry Get(FishKind kind)
    {
        lock (Gate)
        {
            var entry = Made(kind, BlockMaterials.Animals);
            ShowSheet();
            return entry;
        }
    }

    private static Entry Made(FishKind kind, Material material)
    {
        if (!Fish.TryGetValue(kind, out var entry)) Fish[kind] = entry = Build(FishFigures.Of(kind), material);
        return entry;
    }

    /// <summary>
    /// Baut im Hintergrund die Netze aller Tiere und Fische, damit das erste seiner Art nicht das Bild anhält (bis zu 30 ms). Das Sammelbild folgt am
    /// Ende in einem Zug (<see cref="Tend"/>).
    /// </summary>
    public static void Prepare()
    {
        var material = BlockMaterials.Animals;
        _preparing = true;
        System.Threading.Tasks.Task.Run(() =>
        {
            try
            {
                foreach (var kind in System.Enum.GetValues<EntityKind>())
                    for (byte breed = 0; breed < Breeds.Count(kind); breed++)
                        for (byte variant = 0; variant < AnimalFigures.Variants(kind); variant++)
                        {
                            AnimalFigures.Of(kind, variant, breed); // das Langsame, ohne jemanden aufzuhalten
                            lock (Gate) Made(kind, variant, breed, material);
                        }
                foreach (var kind in System.Enum.GetValues<FishKind>())
                {
                    FishFigures.Of(kind);
                    lock (Gate) Made(kind, material);
                }
            }
            catch (System.Exception e)
            {
                GD.PushError($"Tiere vorbereiten: {e.Message}"); // dann baut sie wie früher, wer sie braucht
            }
            finally
            {
                _preparing = false;
            }
        });
    }

    /// <summary>In jedem Bild auf dem Haupt-Thread: Sind alle vorbereitet, geht ihr Sammelbild auf die Grafikkarte.</summary>
    public static void Tend()
    {
        if (_preparing || !_stale) return;
        lock (Gate) ShowSheet();
    }

    private static void ShowSheet()
    {
        if (!_stale) return;
        _stale = false;
        if (_texture is null)
        {
            _texture = ImageTexture.CreateFromImage(_sheet!);
            BlockMaterials.Animals.SetShaderParameter("coat", _texture);
        }
        else _texture.Update(_sheet!);
    }

    private static readonly Dictionary<(EntityKind, byte, byte), Entry?> Halters = new();

    /// <summary>Netz des Halfters zu diesem Tier, an denselben Gelenken; null, wenn es keines trägt.</summary>
    public static Entry? Halter(EntityKind kind, byte variant, byte breed)
    {
        if (!Halters.TryGetValue((kind, variant, breed), out var entry))
            Halters[(kind, variant, breed)] = entry = AnimalFigures.HalterFor(kind, variant, breed) is { } fit ? Build(fit.Figure) : null; // auf dem Haupt-Thread
        return entry;
    }

    /// <summary>Legt das Bild einer Figur ins Sammelbild; liefert seine Ecke in Bildpunkten.</summary>
    private static Vector2I Place(Figure f)
    {
        _sheet ??= Image.CreateEmpty(Width, Height, false, Image.Format.Rgb8);
        if (_x + f.TextureWidth > Width) (_x, _y, _row) = (0, _y + _row, 0);
        if (_y + f.TextureHeight > Height) throw new System.InvalidOperationException("Sammelbild der Tiere ist voll");
        var at = new Vector2I(_x, _y);
        _sheet.BlitRect(Image.CreateFromData(f.TextureWidth, f.TextureHeight, false, Image.Format.Rgb8, f.Pixels), new Rect2I(0, 0, f.TextureWidth, f.TextureHeight), at);
        _x += f.TextureWidth;
        _row = System.Math.Max(_row, f.TextureHeight);
        _stale = true;
        return at;
    }

    /// <summary>Netz einer einzelnen Figur, sofort zu sehen.</summary>
    public static Entry Build(Figure f)
    {
        lock (Gate)
        {
            var entry = Build(f, BlockMaterials.Animals);
            ShowSheet();
            return entry;
        }
    }

    private static Entry Build(Figure f, Material material)
    {
        var at = Place(f);
        var size = new System.Numerics.Vector2(f.TextureWidth, f.TextureHeight);
        var (bones, weights) = (new int[f.Positions.Length * 4], new float[f.Positions.Length * 4]);
        var index = f.Joints.Select((j, i) => (j.Joint, i)).ToDictionary(x => x.Joint, x => x.i);
        for (int i = 0; i < f.Positions.Length; i++)
        {
            (bones[i * 4], weights[i * 4]) = (index[f.Parts[i]], 1);
        }
        var a = new Godot.Collections.Array();
        a.Resize((int)Mesh.ArrayType.Max);
        a[(int)Mesh.ArrayType.Vertex] = f.Positions.Select(p => ToGodot(p) * f.Scale).ToArray();
        a[(int)Mesh.ArrayType.Normal] = f.Normals.Select(ToGodot).ToArray();
        a[(int)Mesh.ArrayType.TexUV] = f.Uv.Select(uv => new Vector2((at.X + uv.X * size.X) / Width, (at.Y + uv.Y * size.Y) / Height)).ToArray();
        a[(int)Mesh.ArrayType.Color] = f.Average.Select(c => new Color(c.X, c.Y, c.Z)).ToArray(); // Alpha 1: kein Wind (siehe Common)
        a[(int)Mesh.ArrayType.TexUV2] = f.Glow.Select(g => new Vector2(g, 0)).ToArray(); // y bleibt 0: kein Laub (siehe Common)
        a[(int)Mesh.ArrayType.Bones] = bones;
        a[(int)Mesh.ArrayType.Weights] = weights;
        a[(int)Mesh.ArrayType.Index] = f.Indices;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a);
        mesh.SurfaceSetMaterial(0, material);

        var skin = new Skin();
        for (int i = 0; i < f.Joints.Length; i++) skin.AddBind(i, new Transform3D(Basis.Identity, -ToGodot(f.Joints[i].Pivot) * f.Scale));
        float half = f.Positions.Where((_, i) => f.Parts[i] == Joint.Body).Select(p => System.MathF.Abs(p.X)).DefaultIfEmpty(0).Max() * f.Scale; // ein Halfter hat keinen Rumpf
        return new Entry(f, mesh, skin, half);
    }

    public static Vector3 ToGodot(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);
}
