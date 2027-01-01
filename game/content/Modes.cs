using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

// Die Spielseite des Pakets Modes: was der Server über Zuschauer und Blitze sagt, und der Dampf über den heißen Quellen.

namespace Selfcraft.Game
{
    public partial class GameSession
    {
        private SpringSteamRenderer _springSteam = null!;

        /// <summary>Für den Probelauf.</summary>
        public SpringSteamRenderer SpringSteam => _springSteam;

        partial void ModesNews(ContentMsg msg)
        {
            switch (msg)
            {
                case ModeMsg:
                    _hud.SetSpectator(_client.Spectator);
                    if (_client.Spectator && _inventory.IsOpen) SetInventoryOpen(false);
                    break;
                case HiddenMsg h:
                    _others.SetHidden(h.PlayerId, h.Hidden);
                    break;
                case TemplateMsg t:
                    TemplateNews(t); // content/Modes.Build.cs
                    break;
                case LightningMsg l:
                    if (GetViewport().GetCamera3D() is { } camera) _weather.StrikeAt(camera.GlobalPosition, _renderer.ToLocal(l.At));
                    break;
            }
        }
    }
}

namespace Selfcraft.Game.World
{
    public partial class WeatherRenderer
    {
        /// <summary>Ein Blitz des Servers: Er schlägt genau hier ein (in Bildkoordinaten).</summary>
        public void StrikeAt(Vector3 camera, Vector3 ground)
        {
            var dir = ground - camera;
            dir.Y = 0;
            var side = dir.LengthSquared() > 0.01f ? dir.Normalized().Cross(Vector3.Up).Normalized() : Vector3.Right;
            _boltMesh.ClearSurfaces();
            _boltMesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
            AddBranch(ground + new Vector3(0, 120, 0), ground, side, 1.1f, 14, true);
            _boltMesh.SurfaceEnd();
            _bolt.Visible = true;
            _boltShow = 0.3;
            Flash = 1;
            Bolts++;
            _lastStrike = ground;
            Struck?.Invoke(camera.DistanceTo(ground));
        }

        private Vector3 _lastStrike;

        /// <summary>Für den Probelauf: wo der letzte Blitz des Servers eingeschlagen hat.</summary>
        public Vector3 LastStrike => _lastStrike;
    }

    public partial class FireRenderer
    {
        /// <summary>Dampf über einer heißen Quelle: dünn, träge und weit auseinander.</summary>
        internal static CpuParticles3D SpringSteam()
        {
            var p = SteamCloud(24, 3.2, 0.22f, 0.35f, 0.5f, 2.6f);
            (p.EmissionShape, p.EmissionBoxExtents) = (CpuParticles3D.EmissionShapeEnum.Box, new Vector3(1.6f, 0.05f, 1.6f));
            (p.Direction, p.Spread, p.InitialVelocityMin, p.InitialVelocityMax) = (Vector3.Up, 18, 0.18f, 0.5f);
            (p.Gravity, p.DampingMin, p.DampingMax) = (new Vector3(0.08f, 0.12f, 0.05f), 0.02f, 0.06f);
            return p;
        }
    }

    /// <summary>Sucht in der Nähe des Spielers die Wasserfläche heißer Quellen und lässt Dampf darüber steigen.</summary>
    public partial class SpringSteamRenderer : Node3D
    {
        private const int Around = 32, Above = 14, Cell = 4, Most = 18;
        private readonly ChunkMap _world;
        private readonly WorldRenderer _renderer;
        private readonly Dictionary<BlockPos, CpuParticles3D> _plumes = new();
        private double _wait = 1;

        public SpringSteamRenderer(ChunkMap world, WorldRenderer renderer)
        {
            _world = world;
            _renderer = renderer;
        }

        /// <summary>Wo der Spieler steht.</summary>
        public required Func<Vec3d> Viewer { get; init; }

        /// <summary>Für den Probelauf: wie viele Dampffahnen stehen.</summary>
        public int Count => _plumes.Count;

        public override void _Process(double delta)
        {
            _wait -= delta;
            if (_wait > 0) return;
            _wait = 2;
            Look();
        }

        private void Look()
        {
            var at = Viewer().ToBlockPos();
            var cells = new Dictionary<(int, int), BlockPos>();
            for (int dz = -Around; dz <= Around; dz++)
            for (int dx = -Around; dx <= Around; dx++)
            {
                int x = at.X + dx, z = at.Z + dz;
                if (cells.ContainsKey((x / Cell, z / Cell))) continue;
                for (int y = at.Y + Above; y >= at.Y - Above; y--)
                    if (_world.GetBlock(x, y, z) == ModeBlocks.HotWater && _world.GetBlock(x, y + 1, z) == BlockIds.Air)
                    {
                        cells[(x / Cell, z / Cell)] = new BlockPos(x, y, z);
                        break;
                    }
            }
            var want = cells.Values.OrderBy(p => (p.X - at.X) * (p.X - at.X) + (p.Z - at.Z) * (p.Z - at.Z)).Take(Most).ToHashSet();
            foreach (var gone in _plumes.Keys.Where(k => !want.Contains(k)).ToList())
            {
                _plumes[gone].QueueFree();
                _plumes.Remove(gone);
            }
            foreach (var pos in want)
            {
                if (!_plumes.TryGetValue(pos, out var plume))
                {
                    _plumes[pos] = plume = FireRenderer.SpringSteam();
                    AddChild(plume);
                }
                plume.Position = _renderer.ToLocal(new Vec3d(pos.X + 0.5, pos.Y + 1.0, pos.Z + 0.5));
            }
        }
    }
}
