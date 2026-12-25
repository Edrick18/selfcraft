using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Räucherpfanne: Glut ohne Flamme, ein dünner Faden Rauch, und unter dem Dach steht der Rauch als Schwaden. Wie, das hängt am Raum: In einer
/// geschlossenen Kammer liegt er dicht über allen Feldern unter der Decke, unter einem offenen Dach nur um die Säule, im Freien zieht er mit dem
/// Wind davon. Nachgesehen wird alle zwei Sekunden, damit eine neue Wand, ein Loch im Dach oder eine Fackel auffällt.
/// </summary>
public partial class FireRenderer
{
    private const double SmolderLookSeconds = 2;
    private const float OpenSmokeHeight = 2.8f, OpenSmokeReach = 1.6f;

    private sealed class Smolder
    {
        public int Shape = -1;
        public double Wait = SmolderLookSeconds;
        public Node3D? Smoke;
        public SmokeLight Light;
    }

    private readonly Dictionary<BlockPos, Smolder> _smolders = new();
    private readonly HashSet<BlockPos> _smolderCells = new();
    private Vector2 _smokeWind;

    /// <summary>Für den Probelauf: wie viele Felder unter der Decke hier voller Rauch stehen; −1 ohne schwelende Pfanne, 0 im Freien.</summary>
    public int HazeAt(BlockPos pan) => _smolders.TryGetValue(pan, out var s) ? s.Shape / 100 : -1;

    /// <summary>Für den Probelauf: Rauch aller Pfannen aus- und wieder einblenden, um ihn mit der Wand dahinter zu vergleichen.</summary>
    public void ShowSmokeForProbe(bool shown)
    {
        foreach (var s in _smolders.Values)
            if (s.Smoke is { } smoke) smoke.Visible = shown;
    }

    private void AddSmolder(BlockPos pos, Node3D root, FireSpot spot, uint seed)
    {
        root.AddChild(Embers(new Vector3(spot.X / 16, spot.Y / 16 + 0.01f, spot.Z / 16), spot.Width / 16 * 1.1f, seed % 1000 / 1000f));
        // nicht alle Pfannen im selben Bild nachsehen
        _smolders[pos] = new Smolder { Wait = SmolderLookSeconds * (0.5 + seed % 100 / 200.0) };
        LookAround(pos, root);
    }

    private void TickSmolders(double delta)
    {
        if (_smolders.Count == 0) return;
        _smokeWind = _smokeWind.Lerp(BlockMaterials.WindVelocity, (float)Math.Min(1, delta * 0.7));
        BlockMaterials.SmokeVeil.Put("smoke_wind", _smokeWind.LimitLength(1.6f) * (OpenSmokeReach / 1.6f / (OpenSmokeHeight * OpenSmokeHeight)));
        foreach (var (pos, s) in _smolders)
        {
            if ((s.Wait -= delta) > 0 || !_fires.TryGetValue(pos, out var fire)) continue;
            s.Wait = SmolderLookSeconds;
            LookAround(pos, fire.Node);
        }
    }

    /// <summary>Raum über der Pfanne ansehen und den Rauch neu aufsetzen, wenn er sich geändert hat; das Licht darin zieht immer nach.</summary>
    private void LookAround(BlockPos pos, Node3D root)
    {
        var s = _smolders[pos];
        int roof = 0;
        while (roof <= Rooms.MaxSize && !Rooms.IsWall(_world.GetBlock(pos.X, pos.Y + roof + 1, pos.Z))) roof++;
        bool covered = roof <= Rooms.MaxSize;
        var haze = new List<BlockPos>();
        bool closed = covered && Rooms.Find(_world, pos, _smolderCells) is { IsRoom: true } room && room.Cells <= Larder.DenseCells;
        if (closed) haze.AddRange(_smolderCells.Where(c => Rooms.IsWall(_world.GetBlock(c.X, c.Y + 1, c.Z))));
        else if (covered)
            // offene Seiten: ein Schwaden um die Säule, so weit das Dach reicht
            for (int dx = -1; dx <= 1; dx++)
            for (int dz = -1; dz <= 1; dz++)
            {
                var c = pos.Offset(dx, roof, dz);
                if (!Rooms.IsWall(_world.GetBlock(c)) && Rooms.IsWall(_world.GetBlock(c.X, c.Y + 1, c.Z))) haze.Add(c);
            }
        var light = SmokeLight.Of(_world, pos, haze.Count > 0 ? haze : [pos.Offset(0, 1, 0)]);
        int shape = haze.Count * 100 + Math.Min(roof, 20) * 2 + (closed ? 1 : 0);
        if (shape != s.Shape)
        {
            s.Shape = shape;
            s.Smoke?.QueueFree();
            root.AddChild(s.Smoke = new Node3D());
            s.Smoke.AddChild(Thread(covered ? roof + 1 - Models.PanGlowHeight : OpenSmokeHeight, covered));
            foreach (var part in Haze(haze, pos, MathF.Min(closed ? 1.8f : 1.1f, (roof + 1) * 0.6f), closed)) s.Smoke.AddChild(part);
        }
        else if (light == s.Light) return;
        s.Light = light;
        foreach (var part in s.Smoke!.GetChildren().OfType<GeometryInstance3D>())
        {
            part.Put("smoke_sky", new Vector3(light.Sky, light.SkyX, light.SkyZ));
            part.Put("smoke_torch", new Vector3(light.Torch, light.TorchX, light.TorchZ));
        }
    }

    /// <summary>Der Faden aus der Pfanne: dünn, langsam, oben breiter. Im Freien braucht der Kasten Platz, damit der Wind ihn neigen kann.</summary>
    private static MeshInstance3D Thread(float height, bool covered)
    {
        float wide = covered ? 1.1f : 1 + 2 * OpenSmokeReach;
        var thread = new MeshInstance3D
        {
            // der Knoten sitzt am Fuß des Fadens, von dort rechnet der Shader
            Position = new Vector3(0, Models.PanGlowHeight, 0),
            Mesh = new ArrayMesh(),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        var box = new BoxMesh { Size = new Vector3(wide, height, wide) };
        var arrays = box.GetMeshArrays();
        var at = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        for (int i = 0; i < at.Length; i++) at[i] += new Vector3(0.5f, height / 2, 0.5f);
        arrays[(int)Mesh.ArrayType.Vertex] = at;
        ((ArrayMesh)thread.Mesh).AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        thread.MaterialOverride = BlockMaterials.SmokeVeil;
        thread.Put("smoke_form", new Vector4(height, covered ? 0.62f : 0.5f, 0, covered ? 1 : 2));
        return thread;
    }

    /// <summary>
    /// Schwaden dicht unter der Decke, der nach unten ausläuft; in der geschlossenen Kammer dichter. Die Felder werden zu möglichst großen Rechtecken
    /// zusammengefasst: Eine gewöhnliche Kammer ist ein einziger Kasten ohne Flächen darin.
    /// </summary>
    private static IEnumerable<MeshInstance3D> Haze(List<BlockPos> cells, BlockPos pan, float deep, bool closed)
    {
        var left = cells.ToHashSet();
        foreach (var c in cells.OrderBy(c => (c.Y, c.Z, c.X)))
        {
            if (!left.Contains(c)) continue;
            int w = 1, d = 1;
            while (left.Contains(c.Offset(w, 0, 0))) w++;
            while (Enumerable.Range(0, w).All(x => left.Contains(c.Offset(x, 0, d)))) d++;
            for (int x = 0; x < w; x++)
            for (int z = 0; z < d; z++) left.Remove(c.Offset(x, 0, z));
            float mx = c.X - pan.X + w / 2f, mz = c.Z - pan.Z + d / 2f;
            var haze = new MeshInstance3D
            {
                Position = new Vector3(mx, c.Y - pan.Y + 1 - deep / 2, mz),
                Mesh = new BoxMesh { Size = new Vector3(w, deep, d) },
                MaterialOverride = BlockMaterials.SmokeVeil,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            haze.Put("smoke_form", new Vector4(deep, closed ? 0.6f : 0.45f, closed ? 0 : 1, 0));
            haze.Put("smoke_box", new Vector4(w / 2f, d / 2f, mx, mz));
            yield return haze;
        }
    }
}
