using System;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Blasting;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;

// Die Spielseite von Sprengen (Content/Blasting): Funken an der Lunte, Staubwolke beim Knall.

namespace Selfcraft.Game
{
    public partial class GameSession
    {
        partial void BlastingNews(ContentMsg msg)
        {
            switch (msg)
            {
                case FuseMsg f: Particles.OnFuse(f.Pos.Center); break;
                case BoomMsg b: Particles.OnBlast(b.Pos.Center, b.Bomb); break;
            }
        }
    }
}

namespace Selfcraft.Game.World
{
    public partial class ParticleRenderer
    {
        /// <summary>Für den Probelauf: wie viele Sprengungen zu sehen waren.</summary>
        public int Blasts { get; private set; }

        public void OnFuse(Vec3d at)
        {
            _sim.SpawnLight = (15, 15);
            _sim.Sparks(at.X, at.Y + 0.3, at.Z, 3);
        }

        /// <summary>Feuerschein, ein Ring aus Staub und eine aufsteigende Rauchwolke; die Splitter kommen von den verschwindenden Blöcken.</summary>
        public void OnBlast(Vec3d at, BombKind bomb)
        {
            Blasts++;
            _sim.SpawnLight = (15, 15);
            _sim.Sparks(at.X, at.Y, at.Z, bomb == BombKind.Scrap ? 90 : 50);
            var light = LightAt((at + new Vec3d(0, 1.5, 0)).ToBlockPos());
            float wide = bomb == BombKind.Scrap ? 2.5f : 3.5f;
            for (int i = 0; i < 70; i++)
            {
                float a = R(0, MathF.Tau), far = R(0.2f, wide), up = R(-0.4f, 1.6f);
                byte grey = (byte)_rng.Next(80, 150);
                _sim.Add(new Particle
                {
                    Kind = ParticleKind.Dust, R = grey, G = (byte)(grey - 6), B = (byte)(grey - 14), SkyLight = light.Item1, BlockLight = light.Item2,
                    X = at.X + MathF.Cos(a) * far * 0.6, Y = at.Y + up, Z = at.Z + MathF.Sin(a) * far * 0.6,
                    Vx = MathF.Cos(a) * far * R(0.3f, 1.1f), Vy = R(0.3f, 1.4f), Vz = MathF.Sin(a) * far * R(0.3f, 1.1f),
                    Life = R(1.2f, 2.6f), Size = R(0.3f, 0.75f), Angle = R(0, MathF.Tau), Spin = R(-1, 1), Phase = R(0, MathF.Tau),
                });
            }
        }
    }
}
