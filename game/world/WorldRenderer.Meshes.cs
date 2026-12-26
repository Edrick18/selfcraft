using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Godot;
using Selfcraft.Core.Meshing;

namespace Selfcraft.Game.World;

/// <summary>Netze der Chunks, Teil Felder: legt die Flächen auf dem Hintergrund-Thread in die Grafikkarte.</summary>
public partial class WorldRenderer
{
    /// <summary>
    /// Felder zum Umfüllen. Godot kopiert beim Übernehmen alles, darum dienen sie gleich dem nächsten Netz: Je Netz neue anzulegen, waren beim Fliegen viele
    /// Megabyte je Sekunde, und deren Aufräumen hielt das Spiel an. Es gibt so viele, wie je zugleich gebaut wurde.
    /// </summary>
    private sealed class Buffers
    {
        /// <summary>Ein ungewöhnlich großes Netz (Ecken) wird nicht aufgehoben, es hielte seinen Platz für immer.</summary>
        private const int TooBig = 150_000;

        private static readonly ConcurrentBag<Buffers> Spare = [];

        public Vector3[] At = [], Normals = [], Corners = [];
        public Vector2[] Uvs = [], Looks = [];
        public Color[] Colors = [];
        /// <summary>Je Ecke vier Bytes, siehe <see cref="ToneBytes"/>.</summary>
        public byte[] Tones = [];
        public int[] Indices = [], Map = [], Outline = [];
        public readonly MeshParts.Reused Parts = new();
        public readonly Dictionary<Vector3, int> Known = new(20000);

        public static Buffers Rent() => Spare.TryTake(out var b) ? b : new Buffers();

        public void Return()
        {
            if (At.Length <= TooBig) Spare.Add(this);
        }

        public void Hold(int corners, int indices)
        {
            if (At.Length < corners)
            {
                int room = Math.Max(corners * 5 / 4, 8192);
                (At, Normals, Corners, Uvs, Looks, Colors) = (new Vector3[room], new Vector3[room], new Vector3[room], new Vector2[room], new Vector2[room], new Color[room]);
                (Tones, Map) = (new byte[room * 4], new int[room]);
            }
            if (Indices.Length < indices) (Indices, Outline) = (new int[indices * 5 / 4], new int[indices * 5 / 4]);
        }
    }

    /// <summary>
    /// Baut auf dem Hintergrund-Thread aus den Flächen das Netz der Grafikkarte. Das Umrechnen großer Netze dauerte auf dem Haupt-Thread bis zu
    /// 20 ms, das Spiel blieb so lange stehen. Netze darf Godot von jedem Thread aus anlegen, nur Knoten nicht.
    /// </summary>
    private static (ArrayMesh? Mesh, ArrayMesh? Thin, ArrayMesh? Tufts) Upload(Buffers b, ChunkMeshResult r, Stuff stuff)
    {
        ArrayMesh? mesh = null, thin = null, tufts = null;
        var parts = b.Parts;
        if (parts.FirmIndices.Length > 0)
        {
            int corners = parts.FirmVertices.Length, indices = parts.FirmIndices.Length;
            bool toned = Fill(b, r.Opaque, parts.FirmVertices, parts.FirmIndices);
            Add(ref mesh, b, corners, indices, toned, stuff.Firm);
            // Für Schatten und Tiefe genügt die Lage der Ecken; gemeinsame zählen einmal. Festes steht darum an erster Stelle, Godot nimmt gleiche Nummern
            mesh!.ShadowMesh = Outline(b, corners, indices);
        }
        Part(ref mesh, r.Opaque, parts.LooseVertices, parts.LooseIndices, stuff.Opaque);
        Whole(ref mesh, r.Liquid, stuff.Liquid);
        Whole(ref mesh, r.Glass, stuff.Glass);
        Part(ref thin, r.Opaque, parts.BothVertices, parts.BothIndices, stuff.Both);
        Part(ref tufts, r.Opaque, parts.TuftVertices, parts.TuftIndices, stuff.Both);
        return (mesh, thin, tufts);

        void Part(ref ArrayMesh? to, MeshData m, Span<int> vertices, Span<int> indices, Material material)
        {
            if (indices.Length == 0) return;
            bool toned = Fill(b, m, vertices, indices);
            Add(ref to, b, vertices.Length, indices.Length, toned, material);
        }

        void Whole(ref ArrayMesh? to, MeshData m, Material material)
        {
            if (m.Indices.Count == 0) return;
            bool toned = Fill(b, m);
            Add(ref to, b, m.VertexCount, m.Indices.Count, toned, material);
        }
    }

    /// <summary>Ein Teil eines Netzes (<see cref="MeshParts"/>) in die Felder; wahr: Er braucht <see cref="Buffers.Tones"/>.</summary>
    private static bool Fill(Buffers b, MeshData m, ReadOnlySpan<int> vertices, ReadOnlySpan<int> indices)
    {
        b.Hold(vertices.Length, indices.Length);
        indices.CopyTo(b.Indices);
        bool toned = false;
        for (int k = 0; k < vertices.Length; k++)
        {
            int i = vertices[k];
            Corner(b, k, m, i);
            float cool = i < m.Cool.Count ? m.Cool[i] : 0, steady = i < m.Steady.Count ? m.Steady[i] : 0;
            int cover = i < m.Covers.Count ? (int)m.Covers[i] : 0;
            if (cool == 0 && steady == 0 && cover == 0) continue;
            if (!toned) b.Tones.AsSpan(0, vertices.Length * 4).Clear();
            toned = true;
            (b.Tones[k * 4], b.Tones[k * 4 + 1], b.Tones[k * 4 + 2], b.Tones[k * 4 + 3]) = ((byte)MathF.Round(cool * 255), (byte)MathF.Round(steady * 255), (byte)(cover & 255), (byte)(cover >> 8));
        }
        return toned;
    }

    /// <summary>Ein ganzes Netz (Wasser, Glas) in die Felder, wie <see cref="ToArrays(MeshData)"/>.</summary>
    private static bool Fill(Buffers b, MeshData m)
    {
        int n = m.VertexCount;
        b.Hold(n, m.Indices.Count);
        CollectionsMarshal.AsSpan(m.Indices).CopyTo(b.Indices);
        for (int i = 0; i < n; i++) Corner(b, i, m, i);
        if (m.Cool.Count == 0 && m.Steady.Count == 0 && m.Covers.Count == 0) return false;
        var tones = b.Tones.AsSpan(0, n * 4);
        tones.Clear();
        for (int i = 0; i < m.Cool.Count; i++) tones[i * 4] = (byte)MathF.Round(m.Cool[i] * 255);
        for (int i = 0; i < m.Steady.Count; i++) tones[i * 4 + 1] = (byte)MathF.Round(m.Steady[i] * 255);
        for (int i = 0; i < m.Covers.Count; i++) (tones[i * 4 + 2], tones[i * 4 + 3]) = ((byte)((int)m.Covers[i] & 255), (byte)((int)m.Covers[i] >> 8));
        return true;
    }

    private static void Corner(Buffers b, int to, MeshData m, int i)
    {
        b.At[to] = new Vector3(m.Positions[i * 3], m.Positions[i * 3 + 1], m.Positions[i * 3 + 2]);
        b.Normals[to] = new Vector3(m.Normals[i * 3], m.Normals[i * 3 + 1], m.Normals[i * 3 + 2]);
        b.Uvs[to] = new Vector2(m.Uvs[i * 2], m.Uvs[i * 2 + 1]);
        b.Looks[to] = new Vector2(m.Layers[i], m.Tints[i]);
        b.Colors[to] = new Color(m.Shades[i], m.SkyLight[i], m.BlockLight[i], i < m.Wind.Count ? 1 - m.Wind[i] : 1); // Alpha: 1 − Windanteil
    }

    /// <summary>Die Felder als neue Fläche an ein Netz.</summary>
    private static void Add(ref ArrayMesh? to, Buffers b, int corners, int indices, bool toned, Material material)
    {
        to ??= new ArrayMesh();
        int surface = to.GetSurfaceCount();
        using var a = new Godot.Collections.Array();
        a.Resize((int)Mesh.ArrayType.Max);
        Arrays.Put(a, Mesh.ArrayType.Vertex, Variant.CreateFrom(b.At.AsSpan(0, corners)));
        Arrays.Put(a, Mesh.ArrayType.Normal, Variant.CreateFrom(b.Normals.AsSpan(0, corners)));
        Arrays.Put(a, Mesh.ArrayType.TexUV, Variant.CreateFrom(b.Uvs.AsSpan(0, corners)));
        Arrays.Put(a, Mesh.ArrayType.TexUV2, Variant.CreateFrom(b.Looks.AsSpan(0, corners)));
        Arrays.Put(a, Mesh.ArrayType.Color, Variant.CreateFrom(b.Colors.AsSpan(0, corners)));
        Arrays.Put(a, Mesh.ArrayType.Index, Variant.CreateFrom(b.Indices.AsSpan(0, indices)));
        if (toned) Arrays.Put(a, Mesh.ArrayType.Custom0, Variant.CreateFrom(b.Tones.AsSpan(0, corners * 4))); // Rgba8Unorm, das ist Godots Vorgabe ohne weitere Angabe
        to.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a);
        to.SurfaceSetMaterial(surface, material);
    }

    /// <summary>Nur die Lage der eben gefüllten Ecken, jede einmal; dieselben Dreiecke in derselben Reihenfolge.</summary>
    private static ArrayMesh Outline(Buffers b, int corners, int indices)
    {
        var known = b.Known;
        known.Clear();
        for (int i = 0; i < corners; i++)
            if (!known.TryGetValue(b.At[i], out b.Map[i])) known[b.At[i]] = b.Map[i] = known.Count;
        for (int i = 0; i < corners; i++) b.Corners[b.Map[i]] = b.At[i];
        for (int i = 0; i < indices; i++) b.Outline[i] = b.Map[b.Indices[i]];
        using var a = new Godot.Collections.Array();
        a.Resize((int)Mesh.ArrayType.Max);
        Arrays.Put(a, Mesh.ArrayType.Vertex, Variant.CreateFrom(b.Corners.AsSpan(0, known.Count)));
        Arrays.Put(a, Mesh.ArrayType.Index, Variant.CreateFrom(b.Outline.AsSpan(0, indices)));
        var shadow = new ArrayMesh();
        shadow.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a);
        return shadow;
    }
}
