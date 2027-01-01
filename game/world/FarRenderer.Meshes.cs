using System;
using Godot;
using Selfcraft.Core.Meshing;

namespace Selfcraft.Game.World;

/// <summary>Zeichner des Fernlands, Teil Netze: legt die Flächen auf dem Hintergrund-Thread in die Grafikkarte, mit so wenig je Ecke, wie ihr Stoff braucht.</summary>
public partial class FarRenderer
{
    private static ArrayMesh? Upload(MeshData opaque, MeshData liquid)
    {
        if (opaque.Indices.Count + liquid.Indices.Count == 0) return null;
        var b = MeshBuffers.Rent();
        try { return Upload(b, opaque, liquid); }
        finally { b.Return(); }
    }

    private static ArrayMesh Upload(MeshBuffers b, MeshData opaque, MeshData liquid)
    {
        var mesh = new ArrayMesh();
        if (opaque.Indices.Count > 0)
        {
            Fill(b, opaque);
            for (int i = 0; i < opaque.VertexCount; i++)
            {
                float growth = i < opaque.Covers.Count && opaque.Covers[i] > ChunkMesher.GrowthFrom ? (opaque.Covers[i] - ChunkMesher.GrowthFrom) / ChunkMesher.GrowthSteps : 0;
                b.Colors[i] = new Color(opaque.Shades[i], opaque.SkyLight[i], growth);
            }
            Add(mesh, b, opaque, BlockMaterials.Far, uvs: false);
            // Für die Tiefe genügt die Lage der Ecken; gemeinsame zählen einmal
            using var outline = b.Joined(opaque.VertexCount, opaque.Indices.Count);
            mesh.ShadowMesh = outline;
        }
        if (liquid.Indices.Count > 0)
        {
            Fill(b, liquid);
            for (int i = 0; i < liquid.VertexCount; i++)
            {
                b.Uvs[i] = new Vector2(liquid.Uvs[i * 2], liquid.Uvs[i * 2 + 1]);
                b.Colors[i] = new Color(liquid.Shades[i], liquid.SkyLight[i], 0);
            }
            Add(mesh, b, liquid, BlockMaterials.Liquid, uvs: true);
        }
        return mesh;
    }

    private static void Fill(MeshBuffers b, MeshData m)
    {
        int n = m.VertexCount;
        b.Hold(n, m.Indices.Count);
        for (int i = 0; i < n; i++)
        {
            b.At[i] = new Vector3(m.Positions[i * 3], m.Positions[i * 3 + 1], m.Positions[i * 3 + 2]);
            b.Normals[i] = new Vector3(m.Normals[i * 3], m.Normals[i * 3 + 1], m.Normals[i * 3 + 2]);
            b.Looks[i] = new Vector2(m.Layers[i], m.Tints[i]);
        }
        m.Indices.CopyTo(b.Indices);
    }

    private static void Add(ArrayMesh mesh, MeshBuffers b, MeshData m, Material stuff, bool uvs)
    {
        int n = m.VertexCount;
        using var a = new Godot.Collections.Array();
        a.Resize((int)Mesh.ArrayType.Max);
        a[(int)Mesh.ArrayType.Vertex] = Variant.CreateFrom(b.At.AsSpan(0, n));
        a[(int)Mesh.ArrayType.Normal] = Variant.CreateFrom(b.Normals.AsSpan(0, n));
        if (uvs) a[(int)Mesh.ArrayType.TexUV] = Variant.CreateFrom(b.Uvs.AsSpan(0, n));
        a[(int)Mesh.ArrayType.TexUV2] = Variant.CreateFrom(b.Looks.AsSpan(0, n));
        a[(int)Mesh.ArrayType.Color] = Variant.CreateFrom(b.Colors.AsSpan(0, n));
        a[(int)Mesh.ArrayType.Index] = Variant.CreateFrom(b.Indices.AsSpan(0, m.Indices.Count));
        int surface = mesh.GetSurfaceCount();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a);
        mesh.SurfaceSetMaterial(surface, stuff);
    }
}
