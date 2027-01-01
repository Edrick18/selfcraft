using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using Godot;
using Selfcraft.Core.Meshing;

namespace Selfcraft.Game.World;

/// <summary>
/// Felder zum Umfüllen der Netze in die Grafikkarte, für die nahen Chunks und das Fernland gemeinsam. Godot kopiert beim Übernehmen alles, darum dienen sie
/// gleich dem nächsten Netz: Je Netz neue anzulegen, waren beim Fliegen viele Megabyte je Sekunde, und deren Aufräumen hielt das Spiel an.
/// </summary>
internal sealed class MeshBuffers
{
    /// <summary>
    /// So viele Netze gehen höchstens zugleich in die Grafikkarte. Das Umfüllen ist der kürzere Teil der Arbeit, darum bremst das den Bau nicht; ohne Grenze
    /// hielten mit der Zeit alle Arbeitsfäden eigene Felder, und Godot legt je gleichzeitiger Übergabe einen eigenen Zwischenspeicher an.
    /// </summary>
    internal static readonly int AtOnce = Math.Clamp(System.Environment.ProcessorCount / 6, 2, 4);

    /// <summary>Ein ungewöhnlich großes Netz (Ecken) wird nicht aufgehoben, es hielte seinen Platz für immer.</summary>
    private const int TooBig = 150_000;

    private static readonly SemaphoreSlim Free = new(AtOnce);
    private static readonly ConcurrentBag<MeshBuffers> Spare = [];

    /// <summary>Lage und Richtung; sind die Richtungen übergeben, liegt in ihrem Feld der Umriss (<see cref="Joined"/>).</summary>
    public Vector3[] At = [], Normals = [];
    public Vector2[] Uvs = [], Looks = [];
    public Color[] Colors = [];
    /// <summary>Je Ecke vier Bytes (Anteile des Lichts, Auflage), siehe <see cref="WorldRenderer"/>.</summary>
    public byte[] Tones = [];
    public int[] Indices = [];
    public readonly MeshParts.Reused Parts = new();
    private int[] _map = [];
    private readonly Dictionary<Vector3, int> _known = new(20000);

    /// <summary>Wartet, bis einer der Plätze frei ist. Nur auf einem Hintergrund-Thread, und danach immer <see cref="Return"/>.</summary>
    public static MeshBuffers Rent()
    {
        long asked = Stopwatch.GetTimestamp();
        Free.Wait();
        if (!Spare.TryTake(out var b)) b = new MeshBuffers();
        b._since = Stopwatch.GetTimestamp();
        Interlocked.Increment(ref _count);
        Interlocked.Add(ref _waited, b._since - asked);
        return b;
    }

    private static long _count, _waited, _held;
    private long _since;

    /// <summary>Für den Probelauf: wie viele Netze umgefüllt wurden, wie lange eines im Mittel auf einen Platz wartete und wie lange es ihn hielt (Millisekunden).</summary>
    public static (long Count, double Waited, double Held) ForProbe =>
        (_count, _waited * 1000.0 / Stopwatch.Frequency / Math.Max(1, _count), _held * 1000.0 / Stopwatch.Frequency / Math.Max(1, _count));

    public void Return()
    {
        Interlocked.Add(ref _held, Stopwatch.GetTimestamp() - _since);
        if (At.Length <= TooBig) Spare.Add(this);
        Free.Release();
    }

    /// <summary>Gibt den Vorrat her, wenn keine Welt mehr offen ist.</summary>
    public static void DropSpare() => Spare.Clear();

    public void Hold(int corners, int indices)
    {
        if (At.Length < corners)
        {
            int room = Math.Max(corners * 5 / 4, 8192);
            (At, Normals, Uvs, Looks, Colors) = (new Vector3[room], new Vector3[room], new Vector2[room], new Vector2[room], new Color[room]);
            (Tones, _map) = (new byte[room * 4], new int[room]);
        }
        if (Indices.Length < indices) Indices = new int[indices * 5 / 4];
    }

    /// <summary>
    /// Nur die Lage der eben übergebenen Ecken, jede einmal; dieselben Dreiecke in derselben Reihenfolge. Für Schatten und Tiefe genügt das. Überschreibt
    /// <see cref="Normals"/> und <see cref="Indices"/>, die Godot da schon hat.
    /// </summary>
    public ArrayMesh Joined(int corners, int indices)
    {
        _known.Clear();
        for (int i = 0; i < corners; i++)
        {
            if (!_known.TryGetValue(At[i], out int k)) Normals[_known[At[i]] = k = _known.Count] = At[i];
            _map[i] = k;
        }
        for (int i = 0; i < indices; i++) Indices[i] = _map[Indices[i]];
        using var a = new Godot.Collections.Array();
        a.Resize((int)Mesh.ArrayType.Max);
        WorldRenderer.Arrays.Put(a, Mesh.ArrayType.Vertex, Variant.CreateFrom(Normals.AsSpan(0, _known.Count)));
        WorldRenderer.Arrays.Put(a, Mesh.ArrayType.Index, Variant.CreateFrom(Indices.AsSpan(0, indices)));
        var joined = new ArrayMesh();
        joined.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a);
        return joined;
    }
}
